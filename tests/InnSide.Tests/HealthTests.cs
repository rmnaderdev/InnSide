using System.Net;
using InnSide.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InnSide.Tests;

public sealed class HealthTests(InnSideAppFactory factory)
{
    [Fact]
    public async Task Health_endpoint_is_healthy_with_a_real_database()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Outside_development_health_is_public_and_fails_when_the_database_is_gone()
    {
        const string database = "health";
        var cancellationToken = TestContext.Current.CancellationToken;
        var sharedConnection = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("innsidedb");

        // Its own database, because this test drops it.
        await using var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Demo");
            builder.UseSetting("ConnectionStrings:innsidedb",
                new NpgsqlConnectionStringBuilder(sharedConnection) { Database = database }.ConnectionString);
            builder.UseSetting("ConnectionStrings:redis", "");
        });
        using var client = app.CreateClient();

        using var healthy = await client.GetAsync("/health", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        Assert.Equal("Healthy", await healthy.Content.ReadAsStringAsync(cancellationToken));

        await using (var connection = new NpgsqlConnection(sharedConnection))
        {
            await connection.OpenAsync(cancellationToken);
            await using var drop = new NpgsqlCommand($"DROP DATABASE {database} WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync(cancellationToken);
        }

        using var unhealthy = await client.GetAsync("/health", cancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unhealthy.StatusCode);
        Assert.Equal("Unhealthy", await unhealthy.Content.ReadAsStringAsync(cancellationToken));
    }
}
