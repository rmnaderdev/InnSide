using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Contracts.ShiftLog;

namespace InnSide.UI.Services;

/// <summary>
/// The typed client for the InnSide API. Components call this instead of using HttpClient directly,
/// so the web and MAUI hosts share it and only differ in how the HttpClient is set up.
/// </summary>
/// <remarks>
/// Actions the server can refuse (a request someone else already claimed, say) throw
/// <see cref="ApiProblemException"/> with a message the app can show as is.
/// </remarks>
public sealed class InnSideApiClient(HttpClient http, ApiCredentials credentials)
{
    /// <summary>
    /// Signs in with a username and password. Returns false for a wrong username or password. The
    /// browser gets the sign-in cookie; the MAUI app gets a bearer token and keeps it.
    /// </summary>
    public async Task<bool> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(SignInUri(ApiRoutes.Auth.Login), request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return false;
        }

        // Too many wrong passwords.
        await ThrowIfProblemAsync(response, cancellationToken);
        await KeepTokenAsync(response, cancellationToken);
        return true;
    }

    /// <summary>Signs in as a demo user without a password. Returns false when demo mode is off.</summary>
    public async Task<bool> DemoLoginAsync(string userName, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(
            SignInUri(ApiRoutes.Auth.DemoLogin), new DemoLoginRequest { UserName = userName }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await KeepTokenAsync(response, cancellationToken);
        return true;
    }

    /// <summary>Signs out: ends the cookie session in the browser, and forgets the token in the MAUI app.</summary>
    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(ApiRoutes.Auth.Logout, content: null, cancellationToken);
        credentials.Clear();
        response.EnsureSuccessStatusCode();
    }

    /// <summary>The signed-in user, or null when nobody is signed in (or the MAUI app's token has expired).</summary>
    public async Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = await GetOrDefaultAsync<CurrentUserDto>(ApiRoutes.Auth.Me, HttpStatusCode.Unauthorized, cancellationToken);
        if (user is null)
        {
            credentials.Clear();
        }

        return user;
    }

    /// <summary>Returns the commit hash the server was built from, or null if it doesn't know.</summary>
    public async Task<VersionDto> GetVersionAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<VersionDto>(ApiRoutes.Version, cancellationToken)
        ?? throw new InvalidOperationException("The server returned no version information.");

    /// <summary>The demo accounts for the sign-in page, or null when demo mode is off.</summary>
    public Task<DemoAccountsDto?> GetDemoAccountsAsync(CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<DemoAccountsDto>(ApiRoutes.Auth.DemoAccounts, HttpStatusCode.NotFound, cancellationToken);

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, cancellationToken) ?? [];

    public async Task<IReadOnlyList<LocationDto>> GetLocationsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<LocationDto>>(ApiRoutes.Locations, cancellationToken) ?? [];

    /// <summary>Everyone at the signed-in user's property, by department, then name.</summary>
    public async Task<IReadOnlyList<UserSummaryDto>> GetUsersAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<UserSummaryDto>>(ApiRoutes.Users, cancellationToken) ?? [];

    /// <summary>The signed-in user's department queue: open, in progress, and done today.</summary>
    public async Task<List<RequestSummaryDto>> GetDepartmentRequestsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<RequestSummaryDto>>(ApiRoutes.Requests.Department, cancellationToken) ?? [];

    /// <summary>Requests the signed-in user sent: open, in progress, and closed today.</summary>
    public async Task<List<RequestSummaryDto>> GetMyRequestsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<RequestSummaryDto>>(ApiRoutes.Requests.Mine, cancellationToken) ?? [];

    /// <summary>A request by number, or null if there's no such request at the user's property.</summary>
    public Task<RequestDetailDto?> GetRequestAsync(int number, CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<RequestDetailDto>(ApiRoutes.Requests.ByNumber(number), HttpStatusCode.NotFound, cancellationToken);

    public Task<RequestDetailDto> CreateRequestAsync(CreateRequestDto request, CancellationToken cancellationToken = default) =>
        PostAsync<RequestDetailDto>(ApiRoutes.Requests.Prefix, request, cancellationToken);

    public Task<RequestDetailDto> ClaimRequestAsync(int number, CancellationToken cancellationToken = default) =>
        PostAsync<RequestDetailDto>(ApiRoutes.Requests.Claim(number), body: null, cancellationToken);

    public Task<RequestDetailDto> CompleteRequestAsync(int number, CancellationToken cancellationToken = default) =>
        PostAsync<RequestDetailDto>(ApiRoutes.Requests.Complete(number), body: null, cancellationToken);

    public Task<RequestDetailDto> CancelRequestAsync(int number, CancellationToken cancellationToken = default) =>
        PostAsync<RequestDetailDto>(ApiRoutes.Requests.Cancel(number), body: null, cancellationToken);

    public Task<RequestDetailDto> AddRequestCommentAsync(int number, AddRequestCommentDto comment, CancellationToken cancellationToken = default) =>
        PostAsync<RequestDetailDto>(ApiRoutes.Requests.Comments(number), comment, cancellationToken);

    /// <summary>Every room with its current status and latest update, in board order.</summary>
    public async Task<List<RoomSummaryDto>> GetRoomsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<RoomSummaryDto>>(ApiRoutes.Rooms.Prefix, cancellationToken) ?? [];

    /// <summary>A room with its recent updates, or null if there's no such room at the user's property.</summary>
    public Task<RoomDetailDto?> GetRoomAsync(string number, CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber(number), HttpStatusCode.NotFound, cancellationToken);

    /// <summary>Posts a status, a note, or both, and returns the room after it.</summary>
    public Task<RoomUpdatePostedDto> PostRoomUpdateAsync(string number, PostRoomUpdateDto update, CancellationToken cancellationToken = default) =>
        PostAsync<RoomUpdatePostedDto>(ApiRoutes.Rooms.Updates(number), update, cancellationToken);

    /// <summary>
    /// The shift log, newest first. Each filter is optional: <paramref name="since"/> a time,
    /// <paramref name="date"/> a shift date, <paramref name="shift"/> a shift name, and
    /// <paramref name="departmentId"/> a department (its notes and notes to everyone).
    /// </summary>
    public async Task<List<ShiftNoteDto>> GetShiftLogAsync(
        DateTimeOffset? since = null,
        DateOnly? date = null,
        string? shift = null,
        Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (since is { } sinceValue)
        {
            query.Add($"since={Uri.EscapeDataString(sinceValue.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))}");
        }

        if (date is { } dateValue)
        {
            query.Add($"date={dateValue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        if (!string.IsNullOrEmpty(shift))
        {
            query.Add($"shift={Uri.EscapeDataString(shift)}");
        }

        if (departmentId is { } departmentValue)
        {
            query.Add($"departmentId={departmentValue}");
        }

        var uri = query.Count == 0 ? ApiRoutes.ShiftNotes.Prefix : $"{ApiRoutes.ShiftNotes.Prefix}?{string.Join('&', query)}";
        return await http.GetFromJsonAsync<List<ShiftNoteDto>>(uri, cancellationToken) ?? [];
    }

    /// <summary>Must-read notes the signed-in user still has to acknowledge, newest first.</summary>
    public async Task<List<ShiftNoteDto>> GetMustReadNotesAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.MustRead, cancellationToken) ?? [];

    /// <summary>Writes a note, filed under the shift running now.</summary>
    public Task<ShiftNoteDto> CreateShiftNoteAsync(CreateShiftNoteDto note, CancellationToken cancellationToken = default) =>
        PostAsync<ShiftNoteDto>(ApiRoutes.ShiftNotes.Prefix, note, cancellationToken);

    /// <summary>Acknowledges a must-read note, and returns it with the new acknowledgment.</summary>
    public Task<ShiftNoteDto> AcknowledgeShiftNoteAsync(Guid id, CancellationToken cancellationToken = default) =>
        PostAsync<ShiftNoteDto>(ApiRoutes.ShiftNotes.Acknowledge(id), body: null, cancellationToken);

    /// <summary>
    /// The signed-in user's conversations: All staff, their department's channel, the other
    /// channels, then their direct messages, latest first.
    /// </summary>
    public async Task<List<ConversationSummaryDto>> GetConversationsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<ConversationSummaryDto>>(ApiRoutes.Conversations.Prefix, cancellationToken) ?? [];

    /// <summary>A conversation, or null if there's no such conversation the user can see.</summary>
    public Task<ConversationSummaryDto?> GetConversationAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<ConversationSummaryDto>(ApiRoutes.Conversations.ById(id), HttpStatusCode.NotFound, cancellationToken);

    /// <summary>
    /// A page of a conversation's messages, oldest first: the latest, or the ones sent before
    /// <paramref name="before"/>. Null if there's no such conversation the user can see.
    /// </summary>
    public Task<MessagePageDto?> GetMessagesAsync(Guid id, DateTimeOffset? before = null, CancellationToken cancellationToken = default)
    {
        var uri = before is { } value
            ? $"{ApiRoutes.Conversations.Messages(id)}?before={Uri.EscapeDataString(value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))}"
            : ApiRoutes.Conversations.Messages(id);

        return GetOrDefaultAsync<MessagePageDto>(uri, HttpStatusCode.NotFound, cancellationToken);
    }

    /// <summary>Sends a message, and returns it as everyone else will see it.</summary>
    public Task<MessageDto> SendMessageAsync(Guid conversationId, SendMessageDto message, CancellationToken cancellationToken = default) =>
        PostAsync<MessageDto>(ApiRoutes.Conversations.Messages(conversationId), message, cancellationToken);

    /// <summary>Deletes a message the user sent. Everyone sees that it was deleted, but not its text.</summary>
    public async Task DeleteMessageAsync(Guid conversationId, Guid messageId, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(ApiRoutes.Conversations.Message(conversationId, messageId), cancellationToken);
        await ThrowIfProblemAsync(response, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Marks everything in the conversation read, and returns it with no unread messages.</summary>
    public Task<ConversationSummaryDto> MarkConversationReadAsync(Guid conversationId, CancellationToken cancellationToken = default) =>
        PostAsync<ConversationSummaryDto>(ApiRoutes.Conversations.Read(conversationId), body: null, cancellationToken);

    /// <summary>Tells whoever can see the conversation that the user is typing in it.</summary>
    public async Task NotifyTypingAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(ApiRoutes.Conversations.Typing(conversationId), content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Opens the direct message with someone, starting it if there isn't one yet.</summary>
    public Task<ConversationSummaryDto> StartDirectMessageAsync(Guid userId, CancellationToken cancellationToken = default) =>
        PostAsync<ConversationSummaryDto>(ApiRoutes.Conversations.Direct, new StartDirectMessageDto { UserId = userId }, cancellationToken);

    /// <summary>The MAUI app asks the sign-in endpoints for a bearer token instead of a cookie.</summary>
    private string SignInUri(string route) => credentials.UsesTokens ? $"{route}?useTokens=true" : route;

    private async Task KeepTokenAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();
        if (credentials.UsesTokens)
        {
            var token = await response.Content.ReadFromJsonAsync<BearerTokenDto>(cancellationToken)
                ?? throw new InvalidOperationException("Signing in returned no token.");
            await credentials.SetAsync(token.AccessToken);
        }
    }

    /// <summary>Puts the demo hotel back to its seeded state (a manager, with demo mode on). Every open client then reloads.</summary>
    public async Task ResetDemoDataAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(ApiRoutes.Demo.Reset, content: null, cancellationToken);
        await ThrowIfProblemAsync(response, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<T?> GetOrDefaultAsync<T>(string uri, HttpStatusCode missingStatus, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await http.GetAsync(uri, cancellationToken);
        if (response.StatusCode == missingStatus)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private async Task<T> PostAsync<T>(string uri, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using var response = body is null
            ? await http.PostAsync(uri, content: null, cancellationToken)
            : await http.PostAsJsonAsync(uri, body, cancellationToken);

        await ThrowIfProblemAsync(response, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException($"POST {uri} returned no body.");
    }

    /// <summary>Turns an RFC 7807 problem response into an <see cref="ApiProblemException"/> carrying its message.</summary>
    private static async Task ThrowIfProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            return;
        }

        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(cancellationToken);
        var message = problem?.Detail
            ?? problem?.Errors?.Values.SelectMany(messages => messages).FirstOrDefault()
            ?? problem?.Title
            ?? "Something went wrong.";

        throw new ApiProblemException(response.StatusCode, message);
    }

    private sealed record ProblemBody(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
}

/// <summary>The server refused a request, with a message meant for people.</summary>
public sealed class ApiProblemException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
