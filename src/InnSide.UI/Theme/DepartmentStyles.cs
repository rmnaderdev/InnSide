using InnSide.Contracts.Properties;

namespace InnSide.UI.Theme;

/// <summary>
/// CSS classes that set a department's colors (docs/DESIGN.md "Departments") as the
/// <c>--innside-dept-tint</c>, <c>--innside-dept-text</c> and <c>--innside-dept-dot</c>
/// custom properties. The classes are defined in wwwroot/app.css.
/// </summary>
public static class DepartmentStyles
{
    public const string AllStaff = "innside-dept-all-staff";

    public static string CssClass(DepartmentKind kind) => kind switch
    {
        DepartmentKind.FrontDesk => "innside-dept-front-desk",
        DepartmentKind.Housekeeping => "innside-dept-housekeeping",
        DepartmentKind.Maintenance => "innside-dept-maintenance",
        DepartmentKind.Management => "innside-dept-management",
        _ => AllStaff,
    };
}
