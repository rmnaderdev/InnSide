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
