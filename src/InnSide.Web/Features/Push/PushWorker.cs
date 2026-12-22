using FirebaseAdmin.Messaging;
using InnSide.Contracts;
using InnSide.Web.Data;
using InnSide.Web.Features.Events;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace InnSide.Web.Features.Push;

/// <summary>One notification for one phone.</summary>
/// <param name="UserId">Who it's for. If someone else has signed in on the phone since, it isn't sent.</param>
/// <param name="Title">Can show on a locked phone, like <paramref name="Body"/>: no guest details.</param>
/// <param name="Path">The page to open when it's tapped, e.g. "/requests/1047".</param>
public sealed record PushJob(Guid PropertyId, Guid DeviceId, Guid UserId, string Title, string Body, string Path);

/// <summary>Sends push notifications through Firebase, and forgets phones that Firebase says are gone.</summary>
public sealed class PushWorker(
    IConnectionMultiplexer redis,
    IConfiguration configuration,
    IServiceScopeFactory scopes,
    TenantContext tenant,
    FirebaseMessaging firebase,
    TimeProvider time,
    ILogger<PushWorker> logger) : JobWorker<PushJob>(QueueName, redis, configuration, logger)
{
    public const string QueueName = "push-notifications";

    /// <summary>How long Firebase keeps trying a phone that's offline. Later than this, it's old news.</summary>
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(30);

    protected override async Task HandleAsync(PushJob job, CancellationToken cancellationToken)
    {
        using var tenantScope = tenant.BeginScope(job.PropertyId);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        var device = db.PushDevices.Where(d => d.Id == job.DeviceId && d.UserId == job.UserId);
        var installationId = await device.Select(d => d.InstallationId).SingleOrDefaultAsync(cancellationToken);
        if (installationId is null)
        {
            logger.LogInformation("Skipped a notification: device {DeviceId} signed out or changed hands.", job.DeviceId);
            return;
        }

        try
        {
            await firebase.SendAsync(
                new Message
                {
                    Fid = installationId,
                    Notification = new Notification { Title = job.Title, Body = job.Body },
                    Data = new Dictionary<string, string> { [PushNotifications.PathKey] = job.Path },
                    Android = new AndroidConfig
                    {
                        // Wakes a sleeping phone.
                        Priority = Priority.High,
                        TimeToLive = TimeToLive,
                        // A retry that sends twice replaces the first notification instead of adding another.
                        Notification = new AndroidNotification
                        {
                            ChannelId = PushNotifications.UrgentChannelId,
                            Tag = job.Path,
                            // Android sorts by this, and the client sends the year 1 if it isn't set.
                            EventTimestamp = time.GetUtcNow().UtcDateTime,
                        },
                    },
                },
                cancellationToken);
        }
        catch (FirebaseMessagingException ex) when (ex.MessagingErrorCode == MessagingErrorCode.Unregistered)
        {
            await device.ExecuteDeleteAsync(cancellationToken);
            logger.LogInformation("Removed device {DeviceId}: Firebase says it's gone.", job.DeviceId);
        }
    }
}
