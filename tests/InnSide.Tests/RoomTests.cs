using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Tests.Infrastructure;

namespace InnSide.Tests;

/// <summary>
/// The room board and room updates (Phase 3). Tests share the demo hotel and run in parallel, so
/// each test that posts uses a room of its own, and none of them touches 305 or 211 (which the
/// demo updates live) or a room another test reads.
/// </summary>
public sealed class RoomTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_board_lists_every_room_by_floor_with_the_seeded_updates()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var board = await GetBoardAsync(alex);

        // 3 floors × 12 rooms, in order; areas aren't on the board.
        Assert.Equal(36, board.Count);
        Assert.Equal("101", board[0].Room.Name);
        Assert.Equal("312", board[^1].Room.Name);
        Assert.DoesNotContain(board, r => r.Room.Name == "Lobby");

        var room101 = Room(board, "101");
        Assert.Equal(RoomStatus.Ready, room101.Status);
        Assert.Equal("Maria", room101.Latest?.Author.DisplayName);

        var room107 = Room(board, "107");
        Assert.Equal(RoomStatus.Inspecting, room107.Status);
        Assert.Equal("Jordan", room107.Latest?.Author.DisplayName);

        // A note-only update: no status yet, and the note is the latest thing.
        var room108 = Room(board, "108");
        Assert.Null(room108.Status);
        Assert.Equal(("Left early", "Sam"), (room108.Latest?.Note, room108.Latest?.Author.DisplayName));

        // The demo updates these live, so they start empty.
        Assert.All([Room(board, "305"), Room(board, "211")], room =>
        {
            Assert.Null(room.Status);
            Assert.Null(room.Latest);
        });
    }

    [Fact]
    public async Task Room_detail_shows_the_history_newest_first()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var room = await GetRoomAsync(maria, "208");

        Assert.Equal(RoomStatus.Inspecting, room.Room.Status);
        Assert.Equal(
            [(RoomStatus.Inspecting, "Jordan"), (RoomStatus.Ready, "Maria")],
            room.History.Select(u => (u.Status!.Value, u.Author.DisplayName)));
        Assert.Equal(2, room.Room.Room.Floor);
    }

    [Fact]
    public async Task Posting_a_status_updates_the_board_and_the_history()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostAsync(maria, "302", RoomStatus.Started);

        Assert.Equal(RoomStatus.Started, posted.Update.Status);
        Assert.Equal("Maria", posted.Update.Author.DisplayName);
        Assert.Null(posted.Update.RequestNumber);
        Assert.Equal(RoomStatus.Started, posted.Room.Room.Status);
        Assert.Equal(posted.Update.Id, posted.Room.History[0].Id);

        var readyAfter = await PostAsync(maria, "302", RoomStatus.Ready);
        var board = await GetBoardAsync(maria);
        Assert.Equal(RoomStatus.Ready, Room(board, "302").Status);
        Assert.Equal(readyAfter.Update.Id, Room(board, "302").Latest?.Id);
    }

    [Fact]
    public async Task A_note_only_update_keeps_the_previous_status()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var posted = await PostAsync(alex, "309", status: null, note: "  Early check-in at 11, please prioritize  ");

        Assert.Null(posted.Update.Status);
        Assert.Equal("Early check-in at 11, please prioritize", posted.Update.Note);

        var room = Room(await GetBoardAsync(alex), "309");
        Assert.Equal(RoomStatus.Ready, room.Status);
        Assert.Equal(posted.Update.Id, room.Latest?.Id);
    }

    [Fact]
    public async Task Needs_maintenance_can_send_a_request_to_maintenance_in_one_step()
    {
        await using var daveLive = await factory.ListenForRequestEventsAsync("dave");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");

        var posted = await PostAsync(maria, "306", RoomStatus.NeedsMaintenance, "Leaking bathroom faucet", sendToMaintenance: true);

        var number = Assert.IsType<int>(posted.Update.RequestNumber);
        var request = (await GetRequestAsync(dave, number)).Request;
        Assert.Equal(
            ("Maintenance", "306", "Leaking bathroom faucet", "Maria", RequestStatus.Open, RequestPriority.Normal),
            (request.Department.Name, request.Location?.Name, request.Title, request.CreatedBy.DisplayName, request.Status, request.Priority));

        // It reaches Dave's queue live, like any new request.
        var arrived = await daveLive.WaitForAsync(e => e.Request.Number == number && e.Change == RequestChange.Created);
        Assert.Equal("Maintenance", arrived.Request.Department.Name);
        var davesQueue = await dave.GetFromJsonAsync<List<RequestSummaryDto>>(ApiRoutes.Requests.Department, CancellationToken);
        Assert.Contains(davesQueue!, r => r.Number == number);

        Assert.Equal(RoomStatus.NeedsMaintenance, Room(await GetBoardAsync(maria), "306").Status);
    }

    [Fact]
    public async Task A_maintenance_request_without_a_note_gets_a_default_title()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostAsync(maria, "307", RoomStatus.NeedsMaintenance, sendToMaintenance: true);

        var request = await GetRequestAsync(maria, posted.Update.RequestNumber!.Value);
        Assert.Equal("Room 307 needs maintenance", request.Request.Title);
    }

    [Fact]
    public async Task Needs_maintenance_without_the_switch_sends_no_request()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostAsync(maria, "104", RoomStatus.NeedsMaintenance, "Dave already knows");

        Assert.Null(posted.Update.RequestNumber);
        Assert.Equal(RoomStatus.NeedsMaintenance, posted.Room.Room.Status);
    }

    [Fact]
    public async Task Invalid_updates_are_rejected()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        using var empty = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("105"),
            new PostRoomUpdateDto { Note = "   " }, CancellationToken);
        using var sendWithoutMaintenance = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("105"),
            new PostRoomUpdateDto { Status = RoomStatus.Ready, SendToMaintenance = true }, CancellationToken);
        using var longNote = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("105"),
            new PostRoomUpdateDto { Note = new string('x', RoomUpdateLimits.NoteMaxLength + 1) }, CancellationToken);
        using var area = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("Lobby"),
            new PostRoomUpdateDto { Status = RoomStatus.Ready }, CancellationToken);
        using var unknown = await maria.GetAsync(ApiRoutes.Rooms.ByNumber("999"), CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sendWithoutMaintenance.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longNote.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, area.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        var room = await GetRoomAsync(maria, "105");
        Assert.Empty(room.History);
    }

    [Fact]
    public async Task A_posted_update_reaches_every_open_board_live()
    {
        await using var alexLive = await factory.ListenForRoomEventsAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var posted = await PostAsync(maria, "310", RoomStatus.Ready);

        var received = await alexLive.WaitForAsync(e => e.Update.Id == posted.Update.Id);
        Assert.Equal("310", received.Room.Room.Name);
        Assert.Equal(RoomStatus.Ready, received.Room.Status);
        Assert.Equal(posted.Room.Room.Latest?.Id, received.Room.Latest?.Id);
        Assert.Equal(posted.Update.Author.Id, received.ActorId);
    }

    [Fact]
    public async Task Rooms_and_room_events_stay_within_the_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var oliviaLive = await factory.ListenForRoomEventsAsync(other.UserName);
        await using var alexLive = await factory.ListenForRoomEventsAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var oliviaBoard = await GetBoardAsync(olivia);
        Assert.Equal("901", Assert.Single(oliviaBoard).Room.Name);

        using var read = await olivia.GetAsync(ApiRoutes.Rooms.ByNumber("111"), CancellationToken);
        using var post = await olivia.PostAsJsonAsync(ApiRoutes.Rooms.Updates("111"),
            new PostRoomUpdateDto { Status = RoomStatus.Ready }, CancellationToken);
        using var crossPost = await maria.PostAsJsonAsync(ApiRoutes.Rooms.Updates("901"),
            new PostRoomUpdateDto { Status = RoomStatus.Ready }, CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossPost.StatusCode);

        var posted = await PostAsync(maria, "111", RoomStatus.Started);

        // Once Alex has it, the server has sent it everywhere it's going.
        await alexLive.WaitForAsync(e => e.Update.Id == posted.Update.Id);
        Assert.False(oliviaLive.HasReceived(e => e.Update.Id == posted.Update.Id));
    }

    [Fact]
    public async Task Signed_out_users_cannot_read_the_board()
    {
        using var anonymous = factory.CreateCookieClient();

        using var response = await anonymous.GetAsync(ApiRoutes.Rooms.Prefix, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static RoomSummaryDto Room(IEnumerable<RoomSummaryDto> board, string number) =>
        Assert.Single(board, r => r.Room.Name == number);

    private static async Task<List<RoomSummaryDto>> GetBoardAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<RoomSummaryDto>>(ApiRoutes.Rooms.Prefix, CancellationToken)
            ?? throw new InvalidOperationException("No board.");

    private static async Task<RoomDetailDto> GetRoomAsync(HttpClient client, string number) =>
        await client.GetFromJsonAsync<RoomDetailDto>(ApiRoutes.Rooms.ByNumber(number), CancellationToken)
            ?? throw new InvalidOperationException("No room.");

    private static async Task<RequestDetailDto> GetRequestAsync(HttpClient client, int number) =>
        await client.GetFromJsonAsync<RequestDetailDto>(ApiRoutes.Requests.ByNumber(number), CancellationToken)
            ?? throw new InvalidOperationException("No request.");

    private static async Task<RoomUpdatePostedDto> PostAsync(
        HttpClient client, string room, RoomStatus? status, string? note = null, bool sendToMaintenance = false)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Rooms.Updates(room),
            new PostRoomUpdateDto { Status = status, Note = note, SendToMaintenance = sendToMaintenance }, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<RoomUpdatePostedDto>(CancellationToken)
            ?? throw new InvalidOperationException("No body.");
    }
}
