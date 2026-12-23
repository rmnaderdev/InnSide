using System.Text.Json;
using BullMQ;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Web.Data;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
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

/// <summary>
/// Runs the job that comes due when an urgent request has waited too long: if nobody has claimed it
/// yet, tells the property over the hub.
/// </summary>
public sealed class RequestEscalationWorker(
    IConnectionMultiplexer redis,
    IConfiguration configuration,
    IServiceScopeFactory scopes,
    TenantContext tenant,
    IHubContext<InnSideHub, IInnSideClient> hub,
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

    /// <summary>Lets errors escape, so BullMQ retries the job.</summary>
    private async Task<object?> HandleAsync(Job job, CancellationToken cancellationToken)
    {
        var data = ((JsonElement)job.Data!).Deserialize<RequestEscalationJob>(JsonSerializerOptions.Web)!;

        // Nobody is signed in here, so say which property the query filters should use.
        using var tenantScope = tenant.BeginScope(data.PropertyId);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        var request = await db.Requests.AsNoTracking()
            .WithSummaryData()
            .SingleOrDefaultAsync(r => r.Id == data.RequestId && r.Status == RequestStatus.Open, cancellationToken);
        if (request is null)
        {
            // Claimed, cancelled, or deleted by a demo reset.
            logger.LogInformation("Request {RequestId} no longer needs escalating.", data.RequestId);
            return null;
        }

        await hub.Clients.Group(HubGroups.Property(data.PropertyId)).RequestOverdue(request.ToSummaryDto());
        logger.LogInformation("Escalated request {Number}: nobody has claimed it.", request.Number);
        return null;
    }
}
