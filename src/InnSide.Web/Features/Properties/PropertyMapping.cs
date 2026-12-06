using InnSide.Contracts.Properties;
using InnSide.Web.Data;

namespace InnSide.Web.Features.Properties;

/// <summary>Maps the shared tenant entities to their Contracts DTOs. Load the navigations they read first.</summary>
public static class PropertyMapping
{
    public static DepartmentDto ToDto(this Department department) =>
        new(department.Id, department.Name, department.Kind);

    public static LocationDto ToDto(this Location location) =>
        new(location.Id, location.Name, location.Kind, location.Floor);

    /// <summary>Needs <see cref="AppUser.Department"/> loaded.</summary>
    public static UserSummaryDto ToSummaryDto(this AppUser user) =>
        new(user.Id, user.DisplayName, user.Department.ToDto());
}
