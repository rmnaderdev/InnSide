namespace InnSide.Contracts.Properties;

public sealed record DepartmentDto(Guid Id, string Name, DepartmentKind Kind);

/// <summary>A staff member as other screens show them: name and department (for the avatar colors).</summary>
public sealed record UserSummaryDto(Guid Id, string DisplayName, DepartmentDto Department);

/// <summary>A room ("305") or an area ("Lobby"). Areas have no floor.</summary>
public sealed record LocationDto(Guid Id, string Name, LocationKind Kind, int? Floor);

/// <summary>A shift's start and end in the property's local time. Night runs past midnight, so its end is before its start.</summary>
public sealed record ShiftDto(string Name, TimeOnly Start, TimeOnly End);

public sealed record PropertyDto(Guid Id, string Name, string TimeZoneId, IReadOnlyList<ShiftDto> Shifts);
