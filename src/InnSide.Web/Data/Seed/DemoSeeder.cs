using InnSide.Contracts.Properties;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Data.Seed;

/// <summary>
/// Seeds the demo hotel on startup. Every step checks what already exists, so running it
/// again (or after a later phase adds more steps) only fills in what's missing.
/// </summary>
public sealed class DemoSeeder(
    InnSideDbContext db,
    UserManager<AppUser> userManager,
    TenantContext tenant,
    IHostEnvironment environment,
    ILogger<DemoSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var property = await EnsurePropertyAsync(cancellationToken);

        // Nobody is signed in at startup, so run as the demo property for the filtered reads below.
        using var _ = tenant.BeginScope(property.Id);

        var departments = await EnsureDepartmentsAsync(property, cancellationToken);
        await EnsureLocationsAsync(property, cancellationToken);
        await EnsureShiftsAsync(property, cancellationToken);

        if (environment.IsDevelopment() || environment.IsEnvironment("Demo"))
        {
            await EnsureUsersAsync(property, departments);
        }
    }

    private async Task<Property> EnsurePropertyAsync(CancellationToken cancellationToken)
    {
        var organization = await db.Organizations
            .SingleOrDefaultAsync(o => o.Name == DemoData.OrganizationName, cancellationToken);
        if (organization is null)
        {
            organization = new Organization { Name = DemoData.OrganizationName };
            db.Organizations.Add(organization);
        }

        var property = await db.Properties
            .SingleOrDefaultAsync(p => p.OrganizationId == organization.Id && p.Name == DemoData.PropertyName, cancellationToken);
        if (property is null)
        {
            property = new Property
            {
                Organization = organization,
                Name = DemoData.PropertyName,
                TimeZoneId = DemoData.TimeZoneId,
            };
            db.Properties.Add(property);
            logger.LogInformation("Seeding demo property {Property}", DemoData.PropertyName);
        }

        await db.SaveChangesAsync(cancellationToken);
        return property;
    }

    private async Task<Dictionary<DepartmentKind, Department>> EnsureDepartmentsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.Departments.ToDictionaryAsync(d => d.Name, cancellationToken);

        for (var i = 0; i < DemoData.Departments.Count; i++)
        {
            var (name, kind) = DemoData.Departments[i];
            if (!existing.ContainsKey(name))
            {
                var department = new Department
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    Name = name,
                    Kind = kind,
                    SortOrder = i,
                };
                db.Departments.Add(department);
                existing[name] = department;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return existing.Values.ToDictionary(d => d.Kind);
    }

    private async Task EnsureLocationsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.Locations.Select(l => l.Name).ToHashSetAsync(cancellationToken);
        var sortOrder = 0;

        foreach (var floor in DemoData.Floors)
        {
            for (var room = 1; room <= DemoData.RoomsPerFloor; room++)
            {
                AddIfMissing($"{floor}{room:00}", LocationKind.Room, floor, sortOrder++);
            }
        }

        foreach (var area in DemoData.Areas)
        {
            AddIfMissing(area, LocationKind.Area, floor: null, sortOrder++);
        }

        await db.SaveChangesAsync(cancellationToken);

        void AddIfMissing(string name, LocationKind kind, int? floor, int order)
        {
            if (existing.Contains(name))
            {
                return;
            }

            db.Locations.Add(new Location
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Kind = kind,
                Name = name,
                Floor = floor,
                SortOrder = order,
            });
        }
    }

    private async Task EnsureShiftsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.ShiftDefinitions.Select(s => s.Name).ToHashSetAsync(cancellationToken);

        for (var i = 0; i < DemoData.Shifts.Count; i++)
        {
            var (name, start, end) = DemoData.Shifts[i];
            if (!existing.Contains(name))
            {
                db.ShiftDefinitions.Add(new ShiftDefinition
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    Name = name,
                    StartTime = start,
                    EndTime = end,
                    SortOrder = i,
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUsersAsync(Property property, Dictionary<DepartmentKind, Department> departments)
    {
        foreach (var demoUser in DemoData.Users)
        {
            if (await userManager.FindByNameAsync(demoUser.UserName) is not null)
            {
                continue;
            }

            var user = new AppUser
            {
                UserName = demoUser.UserName,
                DisplayName = demoUser.DisplayName,
                JobTitle = demoUser.JobTitle,
                IsManager = demoUser.IsManager,
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                DepartmentId = departments[demoUser.Department].Id,
            };

            var result = await userManager.CreateAsync(user, DemoData.Password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Couldn't seed demo user '{demoUser.UserName}': {string.Join(" ", result.Errors.Select(e => e.Description))}");
            }
        }
    }
}
