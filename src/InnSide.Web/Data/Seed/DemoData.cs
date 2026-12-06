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
    /// The room updates from docs/DESIGN.md ("Demo data shown in the mockups"), oldest first per
    /// room. Maria posts the housekeeping updates over the last hour and Jordan the inspections;
    /// the front desk posts the notes. 305 and 211 have none: the demo updates them live.
    /// </summary>
    public static readonly IReadOnlyList<DemoRoomUpdate> RoomUpdates =
    [
        // Floor 1
        new("101", "maria", RoomStatus.Ready, Ago(1, 4)),
        new("102", "maria", RoomStatus.Ready, Ago(0, 52)),
        new("103", "maria", RoomStatus.Started, Ago(0, 12)),
        new("106", "maria", RoomStatus.Ready, Ago(0, 40)),
        new("107", "maria", RoomStatus.Ready, Ago(0, 48)),
        new("107", "jordan", RoomStatus.Inspecting, Ago(0, 6)),
        new("108", "sam", null, Ago(2, 10), "Left early"),
        new("110", "maria", RoomStatus.Ready, Ago(1, 1)),
        new("112", "alex", null, Ago(0, 58), "Crib by 3 PM"),

        // Floor 2
        new("202", "maria", RoomStatus.Ready, Ago(0, 35)),
        new("203", "maria", RoomStatus.Started, Ago(0, 8)),
        new("206", "maria", RoomStatus.Ready, Ago(0, 28)),
        new("208", "maria", RoomStatus.Ready, Ago(0, 38)),
        new("208", "jordan", RoomStatus.Inspecting, Ago(0, 3)),
        new("210", "maria", RoomStatus.Started, Ago(0, 15)),
        new("212", "maria", RoomStatus.Ready, Ago(0, 22)),

        // Floor 3
        new("301", "maria", RoomStatus.Ready, Ago(1, 6)),
        new("303", "maria", RoomStatus.Started, Ago(0, 20)),
        new("304", "maria", RoomStatus.Ready, Ago(0, 45)),
        new("308", "maria", RoomStatus.Ready, Ago(0, 41)),
        new("308", "jordan", RoomStatus.Inspecting, Ago(0, 9)),
        new("309", "maria", RoomStatus.Ready, Ago(0, 30)),
        new("311", "maria", RoomStatus.Started, Ago(0, 5)),
        new("312", "alex", null, Ago(1, 4), "Late checkout 1 PM"),
    ];

    /// <summary>
    /// The shift notes from docs/DESIGN.md ("Demo data shown in the mockups"): last night's notes
    /// by Sam, including the must-read one Dave and Jordan already acknowledged, and the Swing
    /// shift's notes before that. Times are property-local clock times on those shifts.
    /// </summary>
    public static readonly IReadOnlyList<DemoShiftNote> ShiftNotes =
    [
        new("Swing", "alex", new TimeOnly(18, 15), DepartmentKind.Maintenance,
            "Ice machine on floor 2 is loud again. The guest in 207 asked about it."),
        new("Swing", "jordan", new TimeOnly(21, 30), To: null,
            "Fire alarm test Monday at 10 AM. Please mention it to guests at check-in."),
        new("Night", "sam", new TimeOnly(2, 14), To: null,
            "Guest in 211 reported a leaking faucet around 2 AM. Towels placed; guest declined a room move. Maintenance, please check first thing.",
            MustRead: true,
            AcknowledgedBy: [new("dave", new TimeOnly(7, 12)), new("jordan", new TimeOnly(7, 31))]),
        new("Night", "sam", new TimeOnly(3, 5), DepartmentKind.FrontDesk,
            "108 left early for a 6 AM flight. Key left in the room; folio already settled in the PMS."),
        new("Night", "sam", new TimeOnly(4, 40), DepartmentKind.Housekeeping,
            "Lobby restroom ran out of paper towels. Restocked from laundry, so the cart needs refilling."),
    ];

    /// <summary>
    /// The channel and direct messages from docs/DESIGN.md ("Demo data shown in the mockups"),
    /// at property-local clock times on "today" (the seed's morning) or a few days before.
    /// Everyone has read everything except Alex's question to Maria.
    /// </summary>
    public static readonly IReadOnlyList<DemoMessage> Messages =
    [
        new("jordan", DaysAgo: 2, new TimeOnly(11, 5), "Holiday schedule draft is posted", Department: DepartmentKind.Management),
        new("dave", DaysAgo: 1, new TimeOnly(14, 30), "Ice machine part arrives Tuesday", Department: DepartmentKind.Maintenance),
        new("jordan", DaysAgo: 1, new TimeOnly(16, 10), "Fire alarm test Monday at 10 AM"),
        new("jordan", DaysAgo: 1, new TimeOnly(17, 15), "Great work on the inspection.", To: "maria"),
        new("jordan", DaysAgo: 0, new TimeOnly(6, 55), "Inspection walk at 10, floors 2 and 3.", Department: DepartmentKind.Housekeeping),
        new("jordan", DaysAgo: 0, new TimeOnly(6, 55, 40), "Maria, can you start with 3?", Department: DepartmentKind.Housekeeping),
        new("maria", DaysAgo: 0, new TimeOnly(7, 2), "On it. Starting on 3 now.", Department: DepartmentKind.Housekeeping),
        new("alex", DaysAgo: 0, new TimeOnly(7, 20), "312 late checkout approved for 1 PM", Department: DepartmentKind.FrontDesk),
        new("maria", DaysAgo: 0, new TimeOnly(7, 35), "Thanks, towels are down in 211", To: "dave"),
        new("alex", DaysAgo: 0, new TimeOnly(7, 52), "Is 210 likely ready by noon?", To: "maria", UnreadByRecipient: true),
    ];

    private static TimeSpan Ago(int hours, int minutes) => new(hours, minutes, 0);
}

/// <summary>A seeded message: in a direct message when <paramref name="To"/> is set, else a department's channel, else All staff.</summary>
/// <param name="From">The sender's username.</param>
/// <param name="DaysAgo">Days before the seed's "today".</param>
/// <param name="At">The property-local clock time.</param>
/// <param name="To">For a direct message: the other person's username.</param>
/// <param name="UnreadByRecipient">For a direct message: the other person hasn't read it yet.</param>
public sealed record DemoMessage(
    string From,
    int DaysAgo,
    TimeOnly At,
    string Text,
    DepartmentKind? Department = null,
    string? To = null,
    bool UnreadByRecipient = false);

/// <param name="Shift">The shift's name.</param>
/// <param name="Author">The author's username.</param>
/// <param name="At">The property-local clock time it was written.</param>
/// <param name="To">The department it's for, or null for everyone.</param>
/// <param name="AcknowledgedBy">Usernames, with the clock time the morning after the night shift.</param>
public sealed record DemoShiftNote(
    string Shift,
    string Author,
    TimeOnly At,
    DepartmentKind? To,
    string Text,
    bool MustRead = false,
    IReadOnlyList<DemoAcknowledgment>? AcknowledgedBy = null);

public sealed record DemoAcknowledgment(string UserName, TimeOnly At);

/// <param name="Room">The room number.</param>
/// <param name="Author">The author's username.</param>
/// <param name="Status">Null for a note-only update.</param>
public sealed record DemoRoomUpdate(string Room, string Author, RoomStatus? Status, TimeSpan Ago, string? Note = null);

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
