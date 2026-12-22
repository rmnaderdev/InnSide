using System.Text.Json;
using BullMQ;
using StackExchange.Redis;

namespace InnSide.Web.Features.Requests;

/// <summary>The <c>RequestEscalation</c> configuration section.</summary>
public sealed class RequestEscalationOptions
{
    public const string SectionName = "RequestEscalation";

    /// <summary>How long an urgent request may wait before it's escalated.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.FromMinutes(5);
}

public sealed record RequestEscalationJob(Guid PropertyId, Guid RequestId);

/// <summary>Runs the job that comes due when an urgent request has waited too long. For now it only logs.</summary>
public sealed class RequestEscalationWorker(
    IConnectionMultiplexer redis,
    IConfiguration configuration,
    ILogger<RequestEscalationWorker> logger) : BackgroundService
{
    public const string QueueName = "request-escalations";

    private static readonly TimeSpan StartRetryInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A worker whose first connection fails never recovers, so don't create one until
                // Redis answers. Once running, it handles lost connections itself.
                await redis.GetDatabase().PingAsync();
                await RunWorkerAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Couldn't start the escalation worker; trying again in {Delay}.", StartRetryInterval);
                await Task.Delay(StartRetryInterval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        // Its own connection rather than the shared one: it blocks while it waits for jobs.
        await using var worker = new Worker(QueueName, HandleAsync, new WorkerOptions
        {
            Connection = ConnectionOptions.FromString(configuration.GetConnectionString("redis")!),
        });
        worker.Error += ex => logger.LogWarning(ex, "The escalation worker hit an error; it keeps running.");
        worker.Failed += (job, ex) => logger.LogError(ex, "Escalation job {JobId} failed.", job?.Id);

        await worker.WaitUntilReadyAsync();
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private Task<object?> HandleAsync(Job job, CancellationToken cancellationToken)
    {
        var data = ((JsonElement)job.Data!).Deserialize<RequestEscalationJob>(JsonSerializerOptions.Web)!;
        logger.LogInformation("Request {RequestId} at property {PropertyId} is due for escalation.", data.RequestId, data.PropertyId);
        return Task.FromResult<object?>(null);
    }
}
