using InnSide.Contracts.Properties;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace InnSide.Tests.Infrastructure;

/// <summary>
/// A second hotel, in its own organization, with one department, one room and two users: Olivia
/// (<see cref="UserName"/>) and Oscar (<see cref="SecondUserName"/>).
/// </summary>
public sealed record OtherProperty(Guid PropertyId, string PropertyName, Guid DepartmentId, Guid LocationId, string UserName, string SecondUserName)
{
    /// <summary>
    /// Creates a new one with unique names, so tests that run in parallel don't share it.
    /// Its department is named "Front desk" like the demo hotel's, which department names allow
    /// because they only need to be unique within a property.
    /// </summary>
    public static async Task<OtherProperty> CreateAsync(InnSideAppFactory factory)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var organization = new Organization { Name = $"Hilltop Hotels {suffix}" };
        var property = new Property { Organization = organization, Name = "Hilltop Hotel", TimeZoneId = "America/Denver" };
        db.Properties.Add(property);
        await db.SaveChangesAsync(cancellationToken);

        var department = new Department
        {
            OrganizationId = organization.Id,
            PropertyId = property.Id,
            Name = "Front desk",
            Kind = DepartmentKind.FrontDesk,
        };
        var location = new Location
        {
            OrganizationId = organization.Id,
            PropertyId = property.Id,
            Kind = LocationKind.Room,
            Name = "901",
            Floor = 9,
        };
        db.Departments.Add(department);
        db.Locations.Add(location);
        await db.SaveChangesAsync(cancellationToken);

        var user = await CreateUserAsync($"olivia-{suffix}", "Olivia");
        var second = await CreateUserAsync($"oscar-{suffix}", "Oscar");

        return new OtherProperty(property.Id, property.Name, department.Id, location.Id, user.UserName!, second.UserName!);

        async Task<AppUser> CreateUserAsync(string userName, string displayName)
        {
            var created = new AppUser
            {
                UserName = userName,
                DisplayName = displayName,
                OrganizationId = organization.Id,
                PropertyId = property.Id,
                DepartmentId = department.Id,
            };
            var result = await userManager.CreateAsync(created, DemoData.Password);
            Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));
            return created;
        }
    }
}
