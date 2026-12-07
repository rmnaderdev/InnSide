using System.Net;
using System.Net.Http.Json;

namespace InnSide.Tests.Infrastructure;

/// <summary>Checks on API responses that any feature's tests can use.</summary>
public static class ApiResponses
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    /// <summary>Asserts a 200 and returns the body. Disposes the response.</summary>
    public static async Task<T> ReadOkAsync<T>(this HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<T>(CancellationToken)
                ?? throw new InvalidOperationException("The response had no body.");
        }
    }

    /// <summary>Asserts a problem response with this status whose message contains <paramref name="detailContains"/>. Disposes the response.</summary>
    public static async Task AssertProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string detailContains)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(CancellationToken);
            Assert.Contains(detailContains, problem?.Detail);
        }
    }

    private sealed record ProblemBody(string? Detail);
}
