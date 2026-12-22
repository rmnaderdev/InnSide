using BullMQ;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Web.Data;
using InnSide.Web.Features.Events;
using InnSide.Web.Features.Push;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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
/// yet, tells the property over the hub, and queues push notifications.
/// </summary>
public sealed class RequestEscalationWorker(
    IConnectionMultiplexer redis,
    IConfiguration configuration,
    IServiceScopeFactory scopes,
    TenantContext tenant,
    IHubContext<InnSideHub, IInnSideClient> hub,
    IOptions<PushOptions> push,
    TimeProvider time,
    ILogger<RequestEscalationWorker> logger) : JobWorker<RequestEscalationJob>(QueueName, redis, configuration, logger)
{
    public const string QueueName = "request-escalations";

    /// <summary>
    /// Only notify phones the app was opened on this recently: as long as a sign-in lasts, so people
    /// who are off shift mostly aren't disturbed.
    /// </summary>
    private static readonly TimeSpan DeviceActiveFor = TimeSpan.FromHours(12);

    private readonly IConnectionMultiplexer _redis = redis;

    protected override async Task HandleAsync(RequestEscalationJob job, CancellationToken cancellationToken)
    {
        // Nobody is signed in here, so say which property the query filters should use.
        using var tenantScope = tenant.BeginScope(job.PropertyId);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        var request = await db.Requests.AsNoTracking()
            .WithSummaryData()
            .SingleOrDefaultAsync(r => r.Id == job.RequestId && r.Status == RequestStatus.Open, cancellationToken);
        if (request is null)
        {
            // Claimed, cancelled, or deleted by a demo reset.
            logger.LogInformation("Request {RequestId} no longer needs escalating.", job.RequestId);
            return;
        }

        // Pushes first: if this job is retried, their IDs keep them from being queued twice.
        if (push.Value.Enabled)
        {
            await QueuePushesAsync(db, request, cancellationToken);
        }

        await hub.Clients.Group(HubGroups.Property(job.PropertyId)).RequestOverdue(request.ToSummaryDto());
        logger.LogInformation("Escalated request {Number}: nobody has claimed it.", request.Number);
    }

    /// <summary>
    /// Queues one push per phone, so a phone that fails is retried alone. Goes to the same people as the
    /// toast (<c>RequestAlerts.ShouldAlertOverdue</c> in InnSide.UI); keep the two in step.
    /// </summary>
    private async Task QueuePushesAsync(InnSideDbContext db, Request request, CancellationToken cancellationToken)
    {
        var activeSince = time.GetUtcNow() - DeviceActiveFor;
        var devices = await db.PushDevices
            .Where(d => d.LastSeenAt >= activeSince
                && (d.User.IsManager || d.User.DepartmentId == request.DepartmentId || d.UserId == request.CreatedById))
            .Select(d => new { d.Id, d.UserId })
            .ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        // No title: people type guest details into it, and this can show on a locked phone.
        var body = request.Location is { } location ? $"{request.Department.Name} · {location.Name}" : request.Department.Name;

        await using var queue = JobQueues.Open(PushWorker.QueueName, _redis);
        foreach (var device in devices)
        {
            await queue.AddAsync(
                "request-unclaimed",
                new PushJob(request.PropertyId, device.Id, device.UserId, "Urgent request unclaimed", body, $"/requests/{request.Number}"),
                new JobsOptions { JobId = $"{request.Id}-{device.Id}" });
        }
    }
}
