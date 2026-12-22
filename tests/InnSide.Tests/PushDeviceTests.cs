using System.Net;
using InnSide.Contracts;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Features.Push;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InnSide.Tests;

/// <summary>Registering phones for push notifications. Each test uses its own made-up installation ID.</summary>
public sealed class PushDeviceTests(InnSideAppFactory factory)
{
    private readonly string _phone = $"test-{Guid.NewGuid():N}";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registering_again_updates_the_same_device()
    {
        await RegisterAsync("maria");
        var first = await FindAsync(DemoPropertyId);
        await RegisterAsync("maria");
        var second = await FindAsync(DemoPropertyId);

        Assert.Equal("maria", first?.User.UserName);
        Assert.Equal(first?.Id, second?.Id);
        Assert.True(second?.LastSeenAt > first?.LastSeenAt);
    }

    [Fact]
    public async Task A_shared_phone_moves_to_whoever_signs_in_next()
    {
        await RegisterAsync("maria");
        await RegisterAsync("dave");

        Assert.Equal("dave", (await FindAsync(DemoPropertyId))?.User.UserName);

        // Maria signing out elsewhere must not stop Dave's notifications.
        await RemoveAsync("maria");
        Assert.NotNull(await FindAsync(DemoPropertyId));

        await RemoveAsync("dave");
        Assert.Null(await FindAsync(DemoPropertyId));
    }

    [Fact]
    public async Task A_phone_can_move_to_another_property()
    {
        var other = await OtherProperty.CreateAsync(factory);

        await RegisterAsync("maria");
        await RegisterAsync(other.UserName);

        Assert.Null(await FindAsync(DemoPropertyId));
        Assert.Equal(other.UserName, (await FindAsync(_ => other.PropertyId))?.User.UserName);
    }

    [Fact]
    public async Task Registering_needs_a_signed_in_user_and_a_sensible_id()
    {
        using var anonymous = factory.CreateCookieClient();
        using var refused = await anonymous.PutAsync(ApiRoutes.PushDevices.ById(_phone), null, CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);

        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var tooLong = await maria.PutAsync(ApiRoutes.PushDevices.ById(new string('x', 201)), null, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    private async Task RegisterAsync(string userName)
    {
        using var client = await factory.CreateSignedInClientAsync(userName);
        using var response = await client.PutAsync(ApiRoutes.PushDevices.ById(_phone), null, CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task RemoveAsync(string userName)
    {
        using var client = await factory.CreateSignedInClientAsync(userName);
        using var response = await client.DeleteAsync(ApiRoutes.PushDevices.ById(_phone), CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static Guid DemoPropertyId(InnSideDbContext db) =>
        db.Properties.Single(p => p.Name == InnSide.Web.Data.Seed.DemoData.PropertyName).Id;

    /// <summary>This test's phone, as the given property sees it.</summary>
    private async Task<PushDevice?> FindAsync(Func<InnSideDbContext, Guid> property)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        using var _ = factory.Services.GetRequiredService<TenantContext>().BeginScope(property(db));
        return await db.PushDevices.AsNoTracking().Include(d => d.User)
            .SingleOrDefaultAsync(d => d.InstallationId == _phone, CancellationToken);
    }
}
