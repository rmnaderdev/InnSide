using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Tests.Infrastructure;

namespace InnSide.Tests;

/// <summary>
/// Requests between departments (Phase 2). Tests share the demo hotel with each other, so each
/// one creates its own request and checks it by id, never by counting a whole queue.
/// </summary>
public sealed class RequestTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_request_is_numbered_and_lands_in_the_target_queue()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");
        var room305 = await LocationIdAsync(alex, "305");

        var created = await CreateAsync(alex, housekeeping, "Early check-in at 11, please prioritize",
            RequestPriority.Urgent, room305, details: "Guest asked for a quiet king.");

        var request = created.Request;
        Assert.True(request.Number > 1046, $"Expected a number after the seeded R-1046, got {request.DisplayNumber}.");
        Assert.Equal(RequestStatus.Open, request.Status);
        Assert.Equal(RequestPriority.Urgent, request.Priority);
        Assert.Equal("Housekeeping", request.Department.Name);
        Assert.Equal("305", request.Location?.Name);
        Assert.Equal("Alex", request.CreatedBy.DisplayName);
        Assert.Equal("Guest asked for a quiet king.", created.Details);

        var mariasQueue = await GetListAsync(maria, ApiRoutes.Requests.Department);
        Assert.Contains(mariasQueue, r => r.Id == request.Id);

        var alexSent = await GetListAsync(alex, ApiRoutes.Requests.Mine);
        Assert.Contains(alexSent, r => r.Id == request.Id);

        // Front desk's own queue doesn't get it.
        var alexQueue = await GetListAsync(alex, ApiRoutes.Requests.Department);
        Assert.DoesNotContain(alexQueue, r => r.Id == request.Id);
    }

    [Fact]
    public async Task Claiming_moves_an_open_request_to_in_progress()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        var claimed = await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));

        Assert.Equal(RequestStatus.InProgress, claimed.Request.Status);
        Assert.Equal("Maria", claimed.Request.ClaimedBy?.DisplayName);
        Assert.NotNull(claimed.Request.ClaimedAt);
    }

    [Fact]
    public async Task Completing_moves_a_claimed_request_to_done_and_keeps_it_in_done_today()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));

        var done = await PostOkAsync(maria, ApiRoutes.Requests.Complete(request.Number));

        Assert.Equal(RequestStatus.Done, done.Request.Status);
        Assert.Equal("Maria", done.Request.CompletedBy?.DisplayName);
        Assert.NotNull(done.Request.CompletedAt);

        var mariasQueue = await GetListAsync(maria, ApiRoutes.Requests.Department);
        Assert.Contains(mariasQueue, r => r.Id == request.Id && r.Status == RequestStatus.Done);
    }

    [Fact]
    public async Task The_creator_can_cancel_an_open_request()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        var cancelled = await PostOkAsync(alex, ApiRoutes.Requests.Cancel(request.Number));

        Assert.Equal(RequestStatus.Cancelled, cancelled.Request.Status);
        Assert.NotNull(cancelled.Request.CancelledAt);

        // It leaves Housekeeping's queue, but stays in Alex's "Sent by me" for the rest of the day.
        var mariasQueue = await GetListAsync(maria, ApiRoutes.Requests.Department);
        Assert.DoesNotContain(mariasQueue, r => r.Id == request.Id);
        var alexSent = await GetListAsync(alex, ApiRoutes.Requests.Mine);
        Assert.Contains(alexSent, r => r.Id == request.Id && r.Status == RequestStatus.Cancelled);
    }

    [Fact]
    public async Task The_creator_can_cancel_a_request_in_progress()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));

        var cancelled = await PostOkAsync(alex, ApiRoutes.Requests.Cancel(request.Number));

        Assert.Equal(RequestStatus.Cancelled, cancelled.Request.Status);
    }

    [Fact]
    public async Task Only_the_target_department_or_a_manager_can_claim()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        await AssertProblemAsync(dave, ApiRoutes.Requests.Claim(request.Number), HttpStatusCode.Forbidden, "Only Housekeeping");

        // Jordan is Management, but managers can step in anywhere.
        var claimed = await PostOkAsync(jordan, ApiRoutes.Requests.Claim(request.Number));
        Assert.Equal("Jordan", claimed.Request.ClaimedBy?.DisplayName);
    }

    [Fact]
    public async Task A_request_can_only_be_claimed_once()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var request = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));

        await AssertProblemAsync(jordan, ApiRoutes.Requests.Claim(request.Number), HttpStatusCode.Conflict, "Maria already claimed");
    }

    [Fact]
    public async Task When_two_people_claim_at_once_exactly_one_wins()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        var responses = await Task.WhenAll(
            maria.PostAsync(ApiRoutes.Requests.Claim(request.Number), content: null, CancellationToken),
            jordan.PostAsync(ApiRoutes.Requests.Claim(request.Number), content: null, CancellationToken));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task An_open_request_cannot_be_marked_done()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        await AssertProblemAsync(maria, ApiRoutes.Requests.Complete(request.Number), HttpStatusCode.Conflict, "Claim this request");
    }

    [Fact]
    public async Task Only_whoever_claimed_it_or_a_manager_can_mark_it_done()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var request = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));

        await AssertProblemAsync(alex, ApiRoutes.Requests.Complete(request.Number), HttpStatusCode.Forbidden, "Only Maria");

        var done = await PostOkAsync(jordan, ApiRoutes.Requests.Complete(request.Number));
        Assert.Equal("Jordan", done.Request.CompletedBy?.DisplayName);
    }

    [Fact]
    public async Task Only_the_creator_can_cancel()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        await AssertProblemAsync(maria, ApiRoutes.Requests.Cancel(request.Number), HttpStatusCode.Forbidden, "Only Alex");
    }

    [Fact]
    public async Task Finished_requests_stay_finished()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var done = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(maria, ApiRoutes.Requests.Claim(done.Number));
        await PostOkAsync(maria, ApiRoutes.Requests.Complete(done.Number));
        var cancelled = (await CreateForHousekeepingAsync(alex)).Request;
        await PostOkAsync(alex, ApiRoutes.Requests.Cancel(cancelled.Number));

        await AssertProblemAsync(alex, ApiRoutes.Requests.Cancel(done.Number), HttpStatusCode.Conflict, "already done");
        await AssertProblemAsync(maria, ApiRoutes.Requests.Complete(done.Number), HttpStatusCode.Conflict, "already done");
        await AssertProblemAsync(maria, ApiRoutes.Requests.Claim(cancelled.Number), HttpStatusCode.Conflict, "cancelled");
        await AssertProblemAsync(alex, ApiRoutes.Requests.Cancel(cancelled.Number), HttpStatusCode.Conflict, "cancelled");
    }

    [Fact]
    public async Task Comments_appear_on_the_request_oldest_first()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        await PostOkAsync(jordan, ApiRoutes.Requests.Comments(request.Number), new AddRequestCommentDto { Text = "If 305 slips, 309 is ready." });
        var afterSecond = await PostOkAsync(alex, ApiRoutes.Requests.Comments(request.Number), new AddRequestCommentDto { Text = "  Thanks!  " });

        Assert.Equal(["If 305 slips, 309 is ready.", "Thanks!"], afterSecond.Comments.Select(c => c.Text));
        Assert.Equal(["Jordan", "Alex"], afterSecond.Comments.Select(c => c.Author.DisplayName));
        Assert.Equal("Thanks!", afterSecond.Request.LatestComment?.Text);

        var reloaded = await alex.GetFromJsonAsync<RequestDetailDto>(ApiRoutes.Requests.ByNumber(request.Number), CancellationToken);
        Assert.Equal(2, reloaded?.Comments.Count);
    }

    [Fact]
    public async Task Empty_comments_are_rejected()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var request = (await CreateForHousekeepingAsync(alex)).Request;

        using var response = await alex.PostAsJsonAsync(
            ApiRoutes.Requests.Comments(request.Number), new AddRequestCommentDto { Text = "   " }, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Creating_needs_a_title_and_a_department_at_this_property()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");

        using var noTitle = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = housekeeping, Title = " " }, CancellationToken);
        using var noDepartment = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { Title = "Extra towels" }, CancellationToken);
        using var unknownDepartment = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = Guid.NewGuid(), Title = "Extra towels" }, CancellationToken);
        using var unknownLocation = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = housekeeping, Title = "Extra towels", LocationId = Guid.NewGuid() }, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, noTitle.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownLocation.StatusCode);
    }

    [Fact]
    public async Task Missing_requests_are_not_found()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        using var get = await alex.GetAsync(ApiRoutes.Requests.ByNumber(999_999), CancellationToken);
        using var claim = await alex.PostAsync(ApiRoutes.Requests.Claim(999_999), content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, claim.StatusCode);
    }

    [Fact]
    public async Task Requests_need_a_signed_in_user()
    {
        using var anonymous = factory.CreateCookieClient();

        using var response = await anonymous.GetAsync(ApiRoutes.Requests.Department, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_demo_requests_from_the_design_are_seeded()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var seeded = new Dictionary<int, RequestDetailDto>();
        for (var number = 1039; number <= 1046; number++)
        {
            var detail = await maria.GetFromJsonAsync<RequestDetailDto>(ApiRoutes.Requests.ByNumber(number), CancellationToken);
            Assert.NotNull(detail);
            seeded[number] = detail;
        }

        var lateCheckout = seeded[1039].Request;
        Assert.Equal(("Front desk", "Maria", "312", RequestStatus.Done, "Alex"),
            (lateCheckout.Department.Name, lateCheckout.CreatedBy.DisplayName, lateCheckout.Location?.Name, lateCheckout.Status, lateCheckout.CompletedBy?.DisplayName));

        var poolTowels = seeded[1041].Request;
        Assert.Equal(("Restock pool towels", RequestStatus.InProgress, "Maria", "Pool"),
            (poolTowels.Title, poolTowels.Status, poolTowels.ClaimedBy?.DisplayName, poolTowels.Location?.Name));

        Assert.Equal(RequestStatus.Open, seeded[1042].Request.Status);
        Assert.Equal("Crib needed before 3 PM", seeded[1043].Request.Title);
        Assert.Equal("Extra towels and two pillows", seeded[1044].Request.Title);
        Assert.All([seeded[1040], seeded[1045], seeded[1046]], d => Assert.Equal(RequestStatus.Done, d.Request.Status));

        // Maria's queue opens with the design's four: R-1041 in progress, R-1042 to R-1044 open.
        // (Whether R-1040 still counts as "done today" depends on when the tests run.)
        var queue = await GetListAsync(maria, ApiRoutes.Requests.Department);
        Assert.Superset(new HashSet<int> { 1041, 1042, 1043, 1044 }, queue.Select(r => r.Number).ToHashSet());
    }

    [Fact]
    public async Task Simultaneous_requests_get_distinct_numbers_starting_at_1001()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var created = await Task.WhenAll(Enumerable.Range(1, 5)
            .Select(i => CreateAsync(olivia, other.DepartmentId, $"Request {i}")));

        Assert.Equal([1001, 1002, 1003, 1004, 1005], created.Select(c => c.Request.Number).Order());
    }

    [Fact]
    public async Task Requests_from_another_property_are_invisible()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var alexRequest = (await CreateForHousekeepingAsync(alex)).Request;
        var oliviaRequest = (await CreateAsync(olivia, other.DepartmentId, "Ice machine is out")).Request;

        // Olivia can't read, claim or comment on the demo hotel's request, even by number.
        using var get = await olivia.GetAsync(ApiRoutes.Requests.ByNumber(alexRequest.Number), CancellationToken);
        using var claim = await olivia.PostAsync(ApiRoutes.Requests.Claim(alexRequest.Number), content: null, CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, claim.StatusCode);

        var oliviaQueue = await GetListAsync(olivia, ApiRoutes.Requests.Department);
        Assert.Equal(oliviaRequest.Id, Assert.Single(oliviaQueue).Id);

        // And nobody at the demo hotel can create a request for her department.
        using var crossProperty = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix,
            new CreateRequestDto { DepartmentId = other.DepartmentId, Title = "Sneaky" }, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, crossProperty.StatusCode);
    }

    [Fact]
    public async Task A_new_request_reaches_the_target_department_live_and_status_changes_reach_the_creator()
    {
        await using var mariaLive = await factory.ListenForRequestEventsAsync("maria");
        await using var alexLive = await factory.ListenForRequestEventsAsync("alex");
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var request = (await CreateForHousekeepingAsync(alex)).Request;

        var arrived = await mariaLive.WaitForAsync(e => e.Request.Id == request.Id && e.Change == RequestChange.Created);
        Assert.Equal(RequestStatus.Open, arrived.Request.Status);
        Assert.Equal(request.CreatedBy.Id, arrived.ActorId);

        var claimed = await PostOkAsync(maria, ApiRoutes.Requests.Claim(request.Number));
        var claimEvent = await alexLive.WaitForAsync(e => e.Request.Id == request.Id && e.Change == RequestChange.Claimed);
        Assert.Equal(RequestStatus.InProgress, claimEvent.Request.Status);
        Assert.Equal(claimed.Request.ClaimedBy!.Id, claimEvent.ActorId);

        await PostOkAsync(maria, ApiRoutes.Requests.Complete(request.Number));
        var doneEvent = await alexLive.WaitForAsync(e => e.Request.Id == request.Id && e.Change == RequestChange.Completed);
        Assert.Equal(RequestStatus.Done, doneEvent.Request.Status);
    }

    [Fact]
    public async Task Request_events_stay_within_the_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var oliviaLive = await factory.ListenForRequestEventsAsync(other.UserName);
        await using var mariaLive = await factory.ListenForRequestEventsAsync("maria");
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var request = (await CreateForHousekeepingAsync(alex)).Request;

        // Once Maria has it, the server has sent it everywhere it's going.
        await mariaLive.WaitForAsync(e => e.Request.Id == request.Id);
        Assert.False(oliviaLive.HasReceived(e => e.Request.Id == request.Id));
    }

    private static async Task<RequestDetailDto> CreateForHousekeepingAsync(HttpClient client) =>
        await CreateAsync(client, await DepartmentIdAsync(client, "Housekeeping"), $"Test request {Guid.NewGuid():N}");

    private static async Task<RequestDetailDto> CreateAsync(
        HttpClient client,
        Guid departmentId,
        string title,
        RequestPriority priority = RequestPriority.Normal,
        Guid? locationId = null,
        string? details = null)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Requests.Prefix, new CreateRequestDto
        {
            DepartmentId = departmentId,
            Title = title,
            Priority = priority,
            LocationId = locationId,
            Details = details,
        }, CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RequestDetailDto>(CancellationToken);
        Assert.NotNull(created);
        Assert.Equal(ApiRoutes.Requests.ByNumber(created.Request.Number), response.Headers.Location?.OriginalString);
        return created;
    }

    private static async Task<RequestDetailDto> PostOkAsync(HttpClient client, string uri, object? body = null)
    {
        using var response = body is null
            ? await client.PostAsync(uri, content: null, CancellationToken)
            : await client.PostAsJsonAsync(uri, body, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<RequestDetailDto>(CancellationToken);
        Assert.NotNull(detail);
        return detail;
    }

    private static async Task AssertProblemAsync(HttpClient client, string uri, HttpStatusCode status, string detailContains)
    {
        using var response = await client.PostAsync(uri, content: null, CancellationToken);

        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(CancellationToken);
        Assert.Contains(detailContains, problem?.Detail);
    }

    private static async Task<List<RequestSummaryDto>> GetListAsync(HttpClient client, string uri) =>
        await client.GetFromJsonAsync<List<RequestSummaryDto>>(uri, CancellationToken) ?? [];

    private static async Task<Guid> DepartmentIdAsync(HttpClient client, string name)
    {
        var departments = await client.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);
        return departments!.Single(d => d.Name == name).Id;
    }

    private static async Task<Guid> LocationIdAsync(HttpClient client, string name)
    {
        var locations = await client.GetFromJsonAsync<List<LocationDto>>(ApiRoutes.Locations, CancellationToken);
        return locations!.Single(l => l.Name == name).Id;
    }

    private sealed record ProblemBody(string? Detail);
}
