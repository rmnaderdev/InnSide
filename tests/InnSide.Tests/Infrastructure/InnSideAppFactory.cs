using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(InnSide.Tests.Infrastructure.InnSideAppFactory))]

namespace InnSide.Tests.Infrastructure;

/// <summary>
/// Runs InnSide.Web in memory against throwaway PostgreSQL and Redis containers.
/// One instance (and one of each container) is shared by every test in the assembly.
/// </summary>
public sealed class InnSideAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same major version the AppHost runs locally.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18.6")
        .WithDatabase("innsidedb")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:8").Build();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        // Start the app (migrations and seeding) once, before any test runs. WebApplicationFactory
        // otherwise starts it lazily without a lock, and parallel tests would each start a host
        // and race to seed the same database.
        StartServer();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:innsidedb", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:redis", _redis.GetConnectionString());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }
}
