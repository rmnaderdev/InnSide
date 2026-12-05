using System.Net;
using InnSide.Tests.Infrastructure;

namespace InnSide.Tests;

public sealed class NotFoundTests(InnSideAppFactory factory)
{
    [Fact]
    public async Task Unknown_page_returns_the_app_with_404()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/no-such-page", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_api_path_returns_a_bare_404()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/no-such-endpoint", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
