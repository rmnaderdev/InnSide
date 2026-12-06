using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Tests.Infrastructure;

namespace InnSide.Tests;

/// <summary>
/// The room board and room updates (Phase 3). Tests share the demo hotel and run in parallel, so
/// each test that posts uses a room of its own, and none posts to a room the seed test checks.
/// </summary>
public sealed class RoomTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_board_shows_every_room_with_the_demo_updates()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var board = await GetBoardAsync(alex);

        // Three floors of twelve, in order. Areas aren't on the board.
        Assert.Equal(36, board.Count);
        Assert.Equal(("101", 1), (board[0].Number, board[0].Floor));
        Assert.Equal(("312", 3), (board[^1].Number, board[^1].Floor));

        var rooms = board.ToDictionary(r => r.Number);
        AssertStatus(rooms["101"], RoomStatus.Ready, "Maria");
        AssertStatus(rooms["107"], RoomStatus.Inspecting, "Jordan");
        AssertStatus(rooms["203"], RoomStatus.Started, "Maria");

        // A note-only update leaves the room as it was: here, not started.
        var noted = rooms["108"];
        Assert.Equal(RoomStatus.NotStarted, noted.Status);
        Assert.Null(noted.LatestUpdate?.Status);
        Assert.Equal("left early", noted.LatestUpdate?.Note);
        Assert.Equal("Sam", noted.LatestUpdate?.Author.DisplayName);

        Assert.Equal(RoomStatus.NotStarted, rooms["104"].Status);
        Assert.Null(rooms["104"].LatestUpdate);
    }

    [Fact]
    public async Task Posting_a_status_changes_the_room_and_adds_to_its_history()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var alex = await factory.CreateSignedInClientAsync("alex");

        await PostOkAsync(maria, "306", new PostRoomUpdateDto { Status = RoomStatus.Started });
        var posted = await PostOkAsync(maria, "306", new PostRoomUpdateDto { Status = RoomStatus.Ready, Note = "  Fresh towels too.  " });

        var room = posted.Room.Room;
        Assert.Equal(RoomStatus.Ready, room.Status);
        Assert.Equal("Maria", room.LatestUpdate?.Author.DisplayName);
        Assert.Equal("Fresh towels too.", room.LatestUpdate?.Note);
        Assert.Null(posted.MaintenanceRequest);
        Assert.Equal([RoomStatus.Ready, RoomStatus.Started], posted.Room.History.Select(u => u.Status));

        // Everyone else sees the same room.
        var detail = await alex.GetFromJsonAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber("306"), CancellationToken);
        Assert.Equal(posted.Room.History.Select(u => u.Id), detail?.History.Select(u => u.Id));
        var board = await GetBoardAsync(alex);
        Assert.Equal(RoomStatus.Ready, board.Single(r => r.Number == "306").Status);
    }

    [Fact]
    public async Task A_note_keeps_the_rooms_status()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var alex = await factory.CreateSignedInClientAsync("alex");
        await PostOkAsync(maria, "307", new PostRoomUpdateDto { Status = RoomStatus.Ready });

        var posted = await PostOkAsync(alex, "307", new PostRoomUpdateDto { Note = "Early check-in at 11, please prioritize" });

        var room = posted.Room.Room;
        Assert.Equal(RoomStatus.Ready, room.Status);
        Assert.Null(room.LatestUpdate?.Status);
        Assert.Equal("Early check-in at 11, please prioritize", room.LatestUpdate?.Note);
        Assert.Equal("Alex", room.LatestUpdate?.Author.DisplayName);
    }

    [Fact]
    public async Task An_update_needs_a_status_or_a_note_that_fits()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        await AssertProblemAsync(maria, "310", new PostRoomUpdateDto { Note = "   " }, HttpStatusCode.BadRequest, "Choose a status or write a note");
        using var tooLong = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("310"),
            new PostRoomUpdateDto { Status = RoomStatus.Ready, Note = new string('x', RoomLimits.NoteMaxLength + 1) }, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        // Nothing was saved.
        var room = await maria.GetFromJsonAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber("310"), CancellationToken);
        Assert.Empty(room!.History);
    }

    [Fact]
    public async Task Needs_maintenance_can_also_send_maintenance_a_request()
    {
        await using var daveLive = await factory.ListenForRequestEventsAsync("dave");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");

        var posted = await PostOkAsync(maria, "211", new PostRoomUpdateDto
        {
            Status = RoomStatus.NeedsMaintenance,
            Note = "Bathroom faucet still dripping, towels down",
            SendToMaintenance = true,
        });

        Assert.Equal(RoomStatus.NeedsMaintenance, posted.Room.Room.Status);
        var request = posted.MaintenanceRequest;
        Assert.NotNull(request);
        Assert.Equal(
            ("Maintenance", "211", "Bathroom faucet still dripping, towels down", RequestPriority.Normal, RequestStatus.Open, "Maria"),
            (request.Department.Name, request.Location?.Name, request.Title, request.Priority, request.Status, request.CreatedBy.DisplayName));

        // Dave hears about it live, and it waits in his queue.
        await daveLive.WaitForAsync(e => e.Request.Id == request.Id && e.Change == RequestChange.Created);
        var davesQueue = await dave.GetFromJsonAsync<List<RequestSummaryDto>>(ApiRoutes.Requests.Department, CancellationToken);
        Assert.Contains(davesQueue!, r => r.Id == request.Id);
    }

    [Fact]
    public async Task Without_a_note_the_maintenance_request_is_titled_needs_maintenance()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostOkAsync(maria, "209", new PostRoomUpdateDto { Status = RoomStatus.NeedsMaintenance, SendToMaintenance = true });

        Assert.Equal("Needs maintenance", posted.MaintenanceRequest?.Title);
        Assert.Equal("209", posted.MaintenanceRequest?.Location?.Name);
    }

    [Fact]
    public async Task Only_needs_maintenance_can_send_maintenance_a_request()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        await AssertProblemAsync(maria, "302", new PostRoomUpdateDto { Status = RoomStatus.Ready, SendToMaintenance = true },
            HttpStatusCode.BadRequest, "Only Needs maintenance");

        // Nothing was saved.
        var room = await maria.GetFromJsonAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber("302"), CancellationToken);
        Assert.Empty(room!.History);
    }

    [Fact]
    public async Task Missing_rooms_and_areas_are_not_found()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        using var missing = await alex.GetAsync(ApiRoutes.Rooms.ByNumber("999"), CancellationToken);
        using var area = await alex.GetAsync(ApiRoutes.Rooms.ByNumber("Lobby"), CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, area.StatusCode);
        await AssertProblemAsync(alex, "999", new PostRoomUpdateDto { Status = RoomStatus.Ready }, HttpStatusCode.NotFound, "doesn't exist");
        await AssertProblemAsync(alex, "Lobby", new PostRoomUpdateDto { Note = "Wet floor" }, HttpStatusCode.NotFound, "doesn't exist");
    }

    [Fact]
    public async Task Rooms_need_a_signed_in_user()
    {
        using var anonymous = factory.CreateCookieClient();

        using var board = await anonymous.GetAsync(ApiRoutes.Rooms.Prefix, CancellationToken);
        using var post = await anonymous.PostAsJsonAsync(
            ApiRoutes.Rooms.Updates("101"), new PostRoomUpdateDto { Status = RoomStatus.Ready }, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, board.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
    }

    [Fact]
    public async Task Rooms_from_another_property_are_invisible()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        await PostOkAsync(olivia, "901", new PostRoomUpdateDto { Status = RoomStatus.Ready });

        var oliviasRoom = Assert.Single(await GetBoardAsync(olivia));
        Assert.Equal((other.LocationId, RoomStatus.Ready), (oliviasRoom.Id, oliviasRoom.Status));
        Assert.DoesNotContain(await GetBoardAsync(alex), r => r.Id == other.LocationId);

        // Alex can't read or post to her room, even by number.
        using var get = await alex.GetAsync(ApiRoutes.Rooms.ByNumber("901"), CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        await AssertProblemAsync(alex, "901", new PostRoomUpdateDto { Status = RoomStatus.Ready }, HttpStatusCode.NotFound, "doesn't exist");
    }

    [Fact]
    public async Task A_room_update_reaches_every_open_board_live()
    {
        // Phase 3 "Done when": maria marks 305 Ready, and alex's board turns 305 green live.
        await using var alexLive = await factory.ListenForRoomEventsAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostOkAsync(maria, "305", new PostRoomUpdateDto { Status = RoomStatus.Ready });

        var updateId = posted.Room.Room.LatestUpdate!.Id;
        var live = await alexLive.WaitForAsync(e => e.Room.LatestUpdate?.Id == updateId);
        Assert.Equal(("305", RoomStatus.Ready, "Maria"), (live.Room.Number, live.Room.Status, live.Room.LatestUpdate?.Author.DisplayName));
    }

    [Fact]
    public async Task Room_events_stay_within_the_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var oliviaLive = await factory.ListenForRoomEventsAsync(other.UserName);
        await using var alexLive = await factory.ListenForRoomEventsAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostOkAsync(maria, "201", new PostRoomUpdateDto { Note = "Guest asked for a late turndown" });

        // Once Alex has it, the server has sent it everywhere it's going.
        var updateId = posted.Room.Room.LatestUpdate!.Id;
        await alexLive.WaitForAsync(e => e.Room.LatestUpdate?.Id == updateId);
        Assert.False(oliviaLive.HasReceived(e => e.Room.LatestUpdate?.Id == updateId));
    }

    private static void AssertStatus(RoomSummaryDto room, RoomStatus status, string author)
    {
        Assert.Equal(status, room.Status);
        Assert.Equal(status, room.LatestUpdate?.Status);
        Assert.Equal(author, room.LatestUpdate?.Author.DisplayName);
    }

    private static async Task<List<RoomSummaryDto>> GetBoardAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<RoomSummaryDto>>(ApiRoutes.Rooms.Prefix, CancellationToken) ?? [];

    private static async Task<RoomUpdatePostedDto> PostOkAsync(HttpClient client, string room, PostRoomUpdateDto update)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Rooms.Updates(room), update, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var posted = await response.Content.ReadFromJsonAsync<RoomUpdatePostedDto>(CancellationToken);
        Assert.NotNull(posted);
        return posted;
    }

    private static async Task AssertProblemAsync(
        HttpClient client, string room, PostRoomUpdateDto update, HttpStatusCode status, string detailContains)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Rooms.Updates(room), update, CancellationToken);

        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(CancellationToken);
        Assert.Contains(detailContains, problem?.Detail);
    }

    private sealed record ProblemBody(string? Detail);
}
