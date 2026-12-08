using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Properties;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InnSide.Tests;

/// <summary>Proves a user can't read another property's data (Phase 1 "Done when").</summary>
public sealed class TenantIsolationTests(InnSideAppFactory factory)
{
    private const int DemoLocationCount = 36 + 5; // 3 floors × 12 rooms, plus 5 areas

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Users_only_see_locations_from_their_own_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var alexSees = await alex.GetFromJsonAsync<List<LocationDto>>(ApiRoutes.Locations, CancellationToken);
        var oliviaSees = await olivia.GetFromJsonAsync<List<LocationDto>>(ApiRoutes.Locations, CancellationToken);

        Assert.NotNull(alexSees);
        Assert.Equal(DemoLocationCount, alexSees.Count);
        Assert.DoesNotContain(alexSees, l => l.Id == other.LocationId);

        Assert.NotNull(oliviaSees);
        Assert.Equal(other.LocationId, Assert.Single(oliviaSees).Id);
    }

    [Fact]
    public async Task Users_only_see_departments_from_their_own_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var alexSees = await alex.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);
        var oliviaSees = await olivia.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);

        Assert.NotNull(alexSees);
        Assert.Equal(["Front desk", "Housekeeping", "Maintenance", "Management"], alexSees.Select(d => d.Name));
        Assert.DoesNotContain(alexSees, d => d.Id == other.DepartmentId);

        Assert.NotNull(oliviaSees);
        Assert.Equal(other.DepartmentId, Assert.Single(oliviaSees).Id);
    }

    [Fact]
    public async Task Users_only_see_people_from_their_own_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var alexSees = await alex.GetFromJsonAsync<List<UserSummaryDto>>(ApiRoutes.Users, CancellationToken);
        var oliviaSees = await olivia.GetFromJsonAsync<List<UserSummaryDto>>(ApiRoutes.Users, CancellationToken);

        // The demo staff by department (Front desk, Housekeeping, Maintenance, Management), then name.
        Assert.NotNull(alexSees);
        Assert.Equal(["Alex", "Sam", "Maria", "Dave", "Jordan"], alexSees.Select(u => u.DisplayName));

        Assert.NotNull(oliviaSees);
        Assert.Equal("Olivia", Assert.Single(oliviaSees).DisplayName);
    }

    [Fact]
    public async Task Current_user_comes_with_their_own_property_and_shifts()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var me = await olivia.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken);

        Assert.NotNull(me);
        Assert.Equal(other.PropertyId, me.Property.Id);
        Assert.NotEqual(DemoData.PropertyName, me.Property.Name);
        // The other hotel has no shift definitions; the demo hotel's must not leak in.
        Assert.Empty(me.Property.Shifts);
    }

    [Fact]
    public async Task With_nobody_signed_in_queries_return_no_tenant_rows()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        Assert.Empty(await db.Locations.ToListAsync(CancellationToken));
        Assert.Empty(await db.Departments.ToListAsync(CancellationToken));
        Assert.Empty(await db.ShiftDefinitions.ToListAsync(CancellationToken));
    }

    [Fact]
    public async Task A_tenant_scope_reads_only_that_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();

        using (tenant.BeginScope(other.PropertyId))
        {
            var locations = await db.Locations.ToListAsync(CancellationToken);
            var users = await db.Users.ToListAsync(CancellationToken);

            Assert.Equal(other.LocationId, Assert.Single(locations).Id);
            Assert.Equal(other.UserName, Assert.Single(users).UserName);
        }
    }
}
