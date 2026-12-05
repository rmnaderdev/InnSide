using InnSide.Tests.Infrastructure;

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
}
