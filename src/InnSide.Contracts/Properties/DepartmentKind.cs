using System.Text.Json.Serialization;

namespace InnSide.Contracts.Properties;

/// <summary>
/// The standard hotel departments. The UI picks each department's colors and icon from its kind.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DepartmentKind>))]
public enum DepartmentKind
{
    FrontDesk,
    Housekeeping,
    Maintenance,
    Management,
}
