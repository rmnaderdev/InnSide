using InnSide.Contracts;
using InnSide.Contracts.Properties;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Properties;

/// <summary>
/// Read-only lists of the signed-in user's property: departments (the request "Send to" picker),
/// locations (the room or area picker, and the room board) and people (the new direct message picker).
/// </summary>
public static class PropertyEndpoints
{
    public static IEndpointRouteBuilder MapPropertyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Departments, GetDepartmentsAsync).RequireAuthorization().WithTags("Property");
        app.MapGet(ApiRoutes.Locations, GetLocationsAsync).RequireAuthorization().WithTags("Property");
        app.MapGet(ApiRoutes.Users, GetUsersAsync).RequireAuthorization().WithTags("Property");

        return app;
    }

    private static async Task<List<DepartmentDto>> GetDepartmentsAsync(InnSideDbContext db, CancellationToken cancellationToken) =>
        await db.Departments
            .OrderBy(d => d.SortOrder)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Kind))
            .ToListAsync(cancellationToken);

    private static async Task<List<LocationDto>> GetLocationsAsync(InnSideDbContext db, CancellationToken cancellationToken) =>
        await db.Locations
            .OrderBy(l => l.SortOrder)
            .Select(l => new LocationDto(l.Id, l.Name, l.Kind, l.Floor))
            .ToListAsync(cancellationToken);

    private static async Task<List<UserSummaryDto>> GetUsersAsync(InnSideDbContext db, CancellationToken cancellationToken) =>
        await db.Users
            .OrderBy(u => u.Department.SortOrder)
            .ThenBy(u => u.DisplayName)
            .Select(u => new UserSummaryDto(u.Id, u.DisplayName, new DepartmentDto(u.Department.Id, u.Department.Name, u.Department.Kind)))
            .ToListAsync(cancellationToken);
}
