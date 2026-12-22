using System.Text.Json;
using BullMQ;
using StackExchange.Redis;

namespace InnSide.Web.Features.Events;

/// <summary>
/// Runs one BullMQ queue's jobs, one at a time. Override <see cref="HandleAsync"/> and let its errors
/// escape, so BullMQ retries the job. It runs with nobody signed in.
/// </summary>
public abstract class JobWorker<TJob>(
    string queueName,
    IConnectionMultiplexer redis,
    IConfiguration configuration,
    ILogger logger) : BackgroundService
{
    private static readonly TimeSpan StartRetryInterval = TimeSpan.FromSeconds(5);

    protected abstract Task HandleAsync(TJob job, CancellationToken cancellationToken);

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
                logger.LogWarning(ex, "Couldn't start the {Queue} worker; trying again in {Delay}.", queueName, StartRetryInterval);
                await Task.Delay(StartRetryInterval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        // Its own connection rather than the shared one: it blocks while it waits for jobs.
        await using var worker = new Worker(queueName, RunJobAsync, new WorkerOptions
        {
            Connection = ConnectionOptions.FromString(configuration.GetConnectionString("redis")!),
        });
        worker.Error += ex => logger.LogWarning(ex, "The {Queue} worker hit an error; it keeps running.", queueName);
        worker.Failed += (job, ex) => logger.LogError(ex, "Job {JobId} in {Queue} failed.", job?.Id, queueName);

        await worker.WaitUntilReadyAsync();
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task<object?> RunJobAsync(Job job, CancellationToken cancellationToken)
    {
        await HandleAsync(((JsonElement)job.Data!).Deserialize<TJob>(JsonSerializerOptions.Web)!, cancellationToken);
        return null;
    }
}
