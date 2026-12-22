using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Google.Apis.Http;

namespace InnSide.Tests.Infrastructure;

/// <summary>
/// Stands in for Firebase's servers: keeps the messages it's sent, and refuses phones the test marks.
/// The real Firebase client runs against it, so its requests and error handling are tested too.
/// </summary>
public sealed class FakeFirebase : Google.Apis.Http.HttpClientFactory
{
    private readonly ConcurrentQueue<JsonElement> _sent = [];

    /// <summary>Phones that have uninstalled the app.</summary>
    public ConcurrentDictionary<string, bool> Gone { get; } = [];

    /// <summary>Phones whose next message fails once, with an error that isn't the phone's fault.</summary>
    public ConcurrentDictionary<string, bool> FailOnce { get; } = [];

    /// <summary>The messages delivered to a phone.</summary>
    public List<JsonElement> SentTo(string installationId) =>
        _sent.Where(m => m.GetProperty("fid").GetString() == installationId).ToList();

    protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => new Handler(this);

    private sealed class Handler(FakeFirebase firebase) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // The client compresses what it sends.
            await using var body = await request.Content!.ReadAsStreamAsync(cancellationToken);
            await using var json = request.Content.Headers.ContentEncoding.Contains("gzip")
                ? new System.IO.Compression.GZipStream(body, System.IO.Compression.CompressionMode.Decompress)
                : body;
            using var document = await JsonDocument.ParseAsync(json, cancellationToken: cancellationToken);
            var message = document.RootElement.GetProperty("message").Clone();
            var phone = message.GetProperty("fid").GetString()!;

            if (firebase.Gone.ContainsKey(phone))
            {
                return Error(HttpStatusCode.NotFound, "NOT_FOUND", "UNREGISTERED");
            }

            if (firebase.FailOnce.TryRemove(phone, out _))
            {
                return Error(HttpStatusCode.BadRequest, "INVALID_ARGUMENT", "INVALID_ARGUMENT");
            }

            firebase._sent.Enqueue(message);
            return Json(HttpStatusCode.OK, """{"name":"projects/test/messages/1"}""");
        }

        private static HttpResponseMessage Error(HttpStatusCode code, string status, string errorCode) => Json(code,
            JsonSerializer.Serialize(new
            {
                error = new
                {
                    code = (int)code,
                    message = "Refused by the test.",
                    status,
                    details = new[]
                    {
                        new Dictionary<string, string>
                        {
                            ["@type"] = "type.googleapis.com/google.firebase.fcm.v1.FcmError",
                            ["errorCode"] = errorCode,
                        },
                    },
                },
            }));

        private static HttpResponseMessage Json(HttpStatusCode code, string body) =>
            new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
