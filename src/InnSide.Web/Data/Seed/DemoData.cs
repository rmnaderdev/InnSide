using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;

namespace InnSide.Web.Data.Seed;

/// <summary>
/// The demo hotel from docs/MVP-PLAN.md ("Demo hotel (seed data)").
/// </summary>
public static class DemoData
{
    public const string OrganizationName = "Lakeside Hospitality";
    public const string PropertyName = "Lakeside Inn";
    public const string TimeZoneId = "America/New_York";

    /// <summary>Seeded only in the Development and Demo environments.</summary>
    public const string Password = "Demo123!";

    public static readonly IReadOnlyList<(string Name, DepartmentKind Kind)> Departments =
    [
        ("Front desk", DepartmentKind.FrontDesk),
        ("Housekeeping", DepartmentKind.Housekeeping),
        ("Maintenance", DepartmentKind.Maintenance),
        ("Management", DepartmentKind.Management),
    ];

    public static readonly IReadOnlyList<int> Floors = [1, 2, 3];

    public const int RoomsPerFloor = 12;

    public static readonly IReadOnlyList<string> Areas = ["Lobby", "Pool", "Fitness room", "Laundry", "Parking lot"];

    public static readonly IReadOnlyList<(string Name, TimeOnly Start, TimeOnly End)> Shifts =
    [
        ("Day", new TimeOnly(7, 0), new TimeOnly(15, 0)),
        ("Swing", new TimeOnly(15, 0), new TimeOnly(23, 0)),
        ("Night", new TimeOnly(23, 0), new TimeOnly(7, 0)),
    ];

    /// <summary>The demo users, in the order the sign-in page lists them.</summary>
    public static readonly IReadOnlyList<DemoUser> Users =
    [
        new("alex", "Alex", DepartmentKind.FrontDesk),
        new("maria", "Maria", DepartmentKind.Housekeeping),
        new("dave", "Dave", DepartmentKind.Maintenance),
        new("jordan", "Jordan", DepartmentKind.Management, JobTitle: "General manager", IsManager: true),
        new("sam", "Sam", DepartmentKind.FrontDesk, JobTitle: "Front desk, nights"),
    ];

    public static bool IsDemoUser(string userName) =>
        Users.Any(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The requests from docs/DESIGN.md ("Demo data shown in the mockups"). Times are relative to
    /// when the seed runs. The demo creates R-1047 and R-1048 live, so these stop at R-1046.
    /// Whoever claims a Done request also completed it.
    /// </summary>
    public static readonly IReadOnlyList<DemoRequest> Requests =
    [
        new(1039, DepartmentKind.FrontDesk, "maria", "312", "Guest asked about a 1 PM late checkout", RequestStatus.Done,
            CreatedAgo: Ago(2, 40), ClaimedBy: "alex", ClaimedAgo: Ago(2, 30), CompletedAgo: Ago(1, 5),
            Details: "Asked me at the cart. They have a 3 PM flight.",
            Comments: [new("alex", Ago(1, 5), "Approved for 1 PM. I let the guest know.")]),
        new(1040, DepartmentKind.Housekeeping, "alex", "204", "Rollaway bed for 204", RequestStatus.Done,
            CreatedAgo: Ago(2, 20), ClaimedBy: "maria", ClaimedAgo: Ago(2, 10), CompletedAgo: Ago(1, 50)),
        new(1041, DepartmentKind.Housekeeping, "jordan", "Pool", "Restock pool towels", RequestStatus.InProgress,
            CreatedAgo: Ago(1, 30), ClaimedBy: "maria", ClaimedAgo: Ago(0, 25),
            Comments: [new("maria", Ago(0, 25), "Grabbing a cart from laundry now.")]),
        new(1042, DepartmentKind.Housekeeping, "jordan", "Lobby", "Coffee spill by the elevator", RequestStatus.Open,
            CreatedAgo: Ago(1, 12)),
        new(1043, DepartmentKind.Housekeeping, "alex", "112", "Crib needed before 3 PM", RequestStatus.Open,
            CreatedAgo: Ago(1, 3), Details: "Family of three arriving this afternoon.",
            Comments: [new("jordan", Ago(0, 55), "The new cribs are in the laundry closet.")]),
        new(1044, DepartmentKind.Housekeeping, "alex", "210", "Extra towels and two pillows", RequestStatus.Open,
            CreatedAgo: Ago(0, 18)),
        new(1045, DepartmentKind.Maintenance, "maria", "106", "Bathroom light flickering", RequestStatus.Done,
            CreatedAgo: Ago(0, 15), ClaimedBy: "dave", ClaimedAgo: Ago(0, 13), CompletedAgo: Ago(0, 7)),
        new(1046, DepartmentKind.FrontDesk, "jordan", "Lobby", "Restock the brochure rack", RequestStatus.Done,
            CreatedAgo: Ago(0, 12), ClaimedBy: "alex", ClaimedAgo: Ago(0, 11), CompletedAgo: Ago(0, 4)),
    ];

    /// <summary>
    /// The room updates from docs/DESIGN.md, with the ages the mockups show. maria posts the
    /// housekeeping updates and jordan the inspections; the notes come from the front desk.
    /// Every other room has no update, including 305 and 211, which change during the demo.
    /// </summary>
    public static readonly IReadOnlyList<DemoRoomUpdate> RoomUpdates =
    [
        new("101", RoomStatus.Ready, "maria", Ago(1, 6)),
        new("102", RoomStatus.Ready, "maria", Ago(0, 52)),
        new("103", RoomStatus.Started, "maria", Ago(0, 12)),
        new("106", RoomStatus.Ready, "maria", Ago(0, 40)),
        new("107", RoomStatus.Inspecting, "jordan", Ago(0, 6)),
        new("108", null, "sam", Ago(3, 55), Note: "left early"),
        new("110", RoomStatus.Ready, "maria", Ago(1, 1)),
        new("112", null, "alex", Ago(1, 2), Note: "crib by 3 PM"),
        new("202", RoomStatus.Ready, "maria", Ago(0, 35)),
        new("203", RoomStatus.Started, "maria", Ago(0, 8)),
        new("206", RoomStatus.Ready, "maria", Ago(0, 28)),
        new("208", RoomStatus.Inspecting, "jordan", Ago(0, 3)),
        new("210", RoomStatus.Started, "maria", Ago(0, 15)),
        new("212", RoomStatus.Ready, "maria", Ago(0, 22)),
        new("301", RoomStatus.Ready, "maria", Ago(1, 3)),
        new("303", RoomStatus.Started, "maria", Ago(0, 20)),
        new("304", RoomStatus.Ready, "maria", Ago(0, 45)),
        new("308", RoomStatus.Inspecting, "jordan", Ago(0, 9)),
        new("309", RoomStatus.Ready, "maria", Ago(0, 30)),
        new("311", RoomStatus.Started, "maria", Ago(0, 5)),
        new("312", null, "alex", Ago(1, 4), Note: "late checkout 1 PM"),
    ];

    /// <summary>
    /// The shift notes from docs/DESIGN.md: yesterday's Swing shift and last night's Night shift,
    /// where "last night" is the latest Night shift that has ended. dave and jordan have already
    /// acknowledged the must-read note, so it shows "2 of 4" and is still waiting for alex and maria.
    /// </summary>
    public static readonly IReadOnlyList<DemoShiftNote> ShiftNotes =
    [
        new("alex", Day: 0, new TimeOnly(18, 15), DepartmentKind.Maintenance,
            "Ice machine on floor 2 is loud again. The guest in 207 asked about it."),
        new("jordan", Day: 0, new TimeOnly(21, 30), To: null,
            "Fire alarm test Monday at 10 AM. Please mention it to guests at check-in."),
        new("sam", Day: 1, new TimeOnly(2, 14), To: null,
            "Guest in 211 reported a leaking faucet around 2 AM. Towels placed; guest declined a room move. Maintenance, please check first thing.",
            IsMustRead: true,
            // At 6:40 and 6:52 AM, before the Night shift ends.
            Acknowledgments: [new("dave", new TimeSpan(4, 26, 0)), new("jordan", new TimeSpan(4, 38, 0))]),
        new("sam", Day: 1, new TimeOnly(3, 5), DepartmentKind.FrontDesk,
            "108 left early for a 6 AM flight. Key left in the room; folio already settled in the PMS."),
        new("sam", Day: 1, new TimeOnly(4, 40), DepartmentKind.Housekeeping,
            "Lobby restroom ran out of paper towels. Restocked from laundry, so the cart needs refilling."),
    ];

    /// <summary>
    /// The channel messages from docs/DESIGN.md. "Today" is this morning, or yesterday morning if
    /// the seed runs before the latest of them (see <c>DemoSeeder</c>). Everyone has read them all.
    /// </summary>
    public static readonly IReadOnlyList<DemoChannelMessage> ChannelMessages =
    [
        new(Channel: null, "jordan", DaysAgo: 1, new TimeOnly(21, 35), "Fire alarm test Monday at 10 AM"),
        new(DepartmentKind.Housekeeping, "jordan", DaysAgo: 0, new TimeOnly(6, 55), "Inspection walk at 10, floors 2 and 3."),
        new(DepartmentKind.Housekeeping, "jordan", DaysAgo: 0, new TimeOnly(6, 55, 40), "Maria, can you start with 3?"),
        new(DepartmentKind.Housekeeping, "maria", DaysAgo: 0, new TimeOnly(7, 2), "On it. Starting on 3 now."),
        new(DepartmentKind.FrontDesk, "alex", DaysAgo: 0, new TimeOnly(7, 20), "312 late checkout approved for 1 PM"),
        new(DepartmentKind.Maintenance, "dave", DaysAgo: 1, new TimeOnly(14, 20), "Ice machine part arrives Tuesday"),
        new(DepartmentKind.Management, "jordan", DaysAgo: 2, new TimeOnly(11, 0), "Holiday schedule draft is posted"),
    ];

    /// <summary>
    /// The direct messages from docs/DESIGN.md, one for each pair of people. Alex's question is the
    /// only seeded message anyone hasn't read: Maria starts with one unread.
    /// </summary>
    public static readonly IReadOnlyList<DemoDirectMessage> DirectMessages =
    [
        new("alex", "maria", DaysAgo: 0, new TimeOnly(7, 52), "Is 210 likely ready by noon?", IsUnread: true),
        new("maria", "dave", DaysAgo: 0, new TimeOnly(7, 35), "Thanks, towels are down in 211"),
        new("jordan", "maria", DaysAgo: 1, new TimeOnly(13, 45), "Great work on the inspection."),
    ];

    private static TimeSpan Ago(int hours, int minutes) => new(hours, minutes, 0);
}

public sealed record DemoUser(
    string UserName,
    string DisplayName,
    DepartmentKind Department,
    string? JobTitle = null,
    bool IsManager = false);

/// <param name="To">The department the request is for.</param>
/// <param name="From">The creator's username.</param>
/// <param name="Location">A room number or area name, or null.</param>
public sealed record DemoRequest(
    int Number,
    DepartmentKind To,
    string From,
    string? Location,
    string Title,
    RequestStatus Status,
    TimeSpan CreatedAgo,
    RequestPriority Priority = RequestPriority.Normal,
    string? Details = null,
    string? ClaimedBy = null,
    TimeSpan? ClaimedAgo = null,
    TimeSpan? CompletedAgo = null,
    IReadOnlyList<DemoComment>? Comments = null);

/// <param name="Author">The author's username.</param>
public sealed record DemoComment(string Author, TimeSpan Ago, string Text);

/// <param name="Room">The room number.</param>
/// <param name="Status">Null for a note-only update.</param>
/// <param name="Author">The author's username.</param>
public sealed record DemoRoomUpdate(string Room, RoomStatus? Status, string Author, TimeSpan Ago, string? Note = null);

/// <param name="Author">The author's username.</param>
/// <param name="Day">0 for the date last night's shift started, 1 for the morning after.</param>
/// <param name="At">The property-local clock time it was written.</param>
/// <param name="To">The department it's addressed to, or null for everyone.</param>
/// <param name="Acknowledgments">Only for must-read notes.</param>
public sealed record DemoShiftNote(
    string Author,
    int Day,
    TimeOnly At,
    DepartmentKind? To,
    string Text,
    bool IsMustRead = false,
    IReadOnlyList<DemoAcknowledgment>? Acknowledgments = null);

/// <param name="User">The username of whoever acknowledged it.</param>
/// <param name="After">How long after the note was written.</param>
public sealed record DemoAcknowledgment(string User, TimeSpan After);

/// <param name="Channel">The department whose channel it's in, or null for All staff.</param>
/// <param name="From">The sender's username.</param>
/// <param name="DaysAgo">0 for the seed's "today", 1 for the day before, and so on.</param>
/// <param name="At">The property-local clock time it was sent.</param>
public sealed record DemoChannelMessage(DepartmentKind? Channel, string From, int DaysAgo, TimeOnly At, string Text);

/// <param name="From">The sender's username.</param>
/// <param name="To">The other person's username.</param>
/// <param name="DaysAgo">0 for the seed's "today", 1 for the day before, and so on.</param>
/// <param name="At">The property-local clock time it was sent.</param>
/// <param name="IsUnread">Whether <paramref name="To"/> hasn't read it yet.</param>
public sealed record DemoDirectMessage(string From, string To, int DaysAgo, TimeOnly At, string Text, bool IsUnread = false);
