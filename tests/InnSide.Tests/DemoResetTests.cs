using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Contracts.ShiftLog;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;

namespace InnSide.Tests;

/// <summary>An app and database of its own, so resetting the demo hotel can't disturb other tests running in parallel.</summary>
public sealed class IsolatedApp : IAsyncLifetime
{
    public InnSideAppFactory Factory { get; } = new();

    public ValueTask InitializeAsync() => Factory.InitializeAsync();

    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}

/// <summary>"Reset demo data" (Phase 7): a manager puts the demo hotel back to its seeded state before the pitch.</summary>
public sealed class DemoResetTests(IsolatedApp app) : IClassFixture<IsolatedApp>
{
    private InnSideAppFactory Factory => app.Factory;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_manager_puts_the_demo_hotel_back_the_way_it_was_seeded()
    {
        using var alex = await Factory.CreateSignedInClientAsync("alex");
        using var maria = await Factory.CreateSignedInClientAsync("maria");
        using var jordan = await Factory.CreateSignedInClientAsync("jordan");
        var housekeeping = (await alex.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken))!
            .Single(d => d.Name == "Housekeeping");

        // A bit of the demo: Alex sends R-1047 and acknowledges the must-read note, Maria marks 305 Ready and replies in Housekeeping.
        using var request = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = housekeeping.Id, Title = "Room 305 early check-in at 11" }, CancellationToken);
        var created = await request.Content.ReadFromJsonAsync<RequestDetailDto>(CancellationToken);
        Assert.Equal(1047, created?.Request.Number);
        var mustRead = Assert.Single((await alex.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.MustRead, CancellationToken))!);
        (await alex.PostAsync(ApiRoutes.ShiftNotes.Acknowledge(mustRead.Id), null, CancellationToken)).Dispose();
        (await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("305"), new PostRoomUpdateDto { Status = RoomStatus.Ready }, CancellationToken)).Dispose();
        var channel = (await maria.GetFromJsonAsync<List<ConversationSummaryDto>>(ApiRoutes.Conversations.Prefix, CancellationToken))!
            .Single(c => c.Name == "Housekeeping");
        (await maria.PostAsJsonAsync(ApiRoutes.Conversations.Messages(channel.Id), new SendMessageDto { Text = "305 is ready." }, CancellationToken)).Dispose();

        await using var mariaLive = Factory.CreateHubConnection(await Factory.GetSignInCookieAsync("maria"));
        var reset = new TaskCompletionSource();
        mariaLive.On(nameof(IInnSideClient.DemoDataReset), () =>
        {
            reset.TrySetResult();
            return Task.CompletedTask;
        });
        await mariaLive.StartAsync(CancellationToken);

        using var response = await jordan.PostAsync(ApiRoutes.Demo.Reset, null, CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await reset.Task.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken);

        // The demo's live steps are gone, and the next request is R-1047 again.
        using var gone = await alex.GetAsync(ApiRoutes.Requests.ByNumber(1047), CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        var room = await alex.GetFromJsonAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber("305"), CancellationToken);
        Assert.Null(room?.Room.LatestUpdate);

        // The seeded history is back, with the same read state: Sam's note waits for Alex, Maria has one unread.
        Assert.Contains((await alex.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.MustRead, CancellationToken))!,
            n => n.Author.DisplayName == "Sam");
        var conversations = (await maria.GetFromJsonAsync<List<ConversationSummaryDto>>(ApiRoutes.Conversations.Prefix, CancellationToken))!;
        Assert.Equal(("Alex", 1), conversations.Where(c => c.UnreadCount > 0).Select(c => (c.Name, c.UnreadCount)).Single());
        Assert.Equal("On it. Starting on 3 now.", conversations.Single(c => c.Name == "Housekeeping").LastMessage?.Text);
        var queue = (await maria.GetFromJsonAsync<List<RequestSummaryDto>>(ApiRoutes.Requests.Department, CancellationToken))!;
        // Done requests drop off the queue at midnight, so compare the open and in-progress ones.
        Assert.Equal(
            DemoData.Requests.Count(r => r.To == DepartmentKind.Housekeeping && r.Status is RequestStatus.Open or RequestStatus.InProgress),
            queue.Count(r => r.IsActive));

        using var next = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = housekeeping.Id, Title = "Room 305 early check-in at 11" }, CancellationToken);
        Assert.Equal(1047, (await next.Content.ReadFromJsonAsync<RequestDetailDto>(CancellationToken))?.Request.Number);
    }

    [Fact]
    public async Task Only_a_manager_is_offered_the_reset_or_can_do_it()
    {
        using var alex = await Factory.CreateSignedInClientAsync("alex");
        using var jordan = await Factory.CreateSignedInClientAsync("jordan");

        Assert.False((await alex.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken))?.CanResetDemoData);
        Assert.True((await jordan.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken))?.CanResetDemoData);

        await (await alex.PostAsync(ApiRoutes.Demo.Reset, null, CancellationToken))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Only a manager");
    }

    [Fact]
    public async Task With_demo_mode_off_there_is_no_reset()
    {
        await using var demoOff = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Demo:Enabled", "false");
            // Without Redis, so this second app doesn't take jobs JobQueueTests is waiting for.
            builder.UseSetting("ConnectionStrings:redis", "");
        });
        using var jordan = demoOff.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var signIn = await jordan.PostAsJsonAsync(
            ApiRoutes.Auth.Login, new LoginRequest { UserName = "jordan", Password = DemoData.Password }, CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);

        Assert.False((await jordan.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken))?.CanResetDemoData);
        using var response = await jordan.PostAsync(ApiRoutes.Demo.Reset, null, CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_reset_needs_a_signed_in_user()
    {
        using var anonymous = Factory.CreateCookieClient();

        using var response = await anonymous.PostAsync(ApiRoutes.Demo.Reset, null, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
