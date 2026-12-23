using BullMQ;
using InnSide.Web.Data;
using InnSide.Web.Features.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace InnSide.Web.Features.Events;

/// <summary>
/// Moves saved outbox events into BullMQ, oldest first. An event can be sent twice (if the app stops
/// before marking it sent), but its ID is the job ID, so BullMQ ignores the second one.
/// </summary>
public sealed class OutboxRelay(
    IServiceScopeFactory scopes,
    IConnectionMultiplexer redis,
    IOptions<RequestEscalationOptions> escalation,
    TimeProvider time,
    ILogger<OutboxRelay> logger) : BackgroundService
{
    private const int BatchSize = 50;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Queue? queue = null;
        var failures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = PollInterval;
            try
            {
                queue ??= CreateQueue();
                await SendWaitingEventsAsync(queue, stoppingToken);
                failures = 0;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A queue that failed to connect never recovers, so start over with a new one.
                // It borrows the shared connection, so there's nothing to close.
                queue = null;
                failures++;
                delay = DelayAfterFailure(failures);
                logger.LogWarning(ex, "Couldn't send outbox events (failure {Failures}); trying again in {Delay}.", failures, delay);
            }

            await Task.Delay(delay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>How long to wait after the relay has failed this many times in a row (1 or more).</summary>
    private static TimeSpan DelayAfterFailure(int failures)
    {
        // Doubles from 2 seconds, up to 5 minutes. Kept as a double until it's capped: as an int,
        // it overflows to a negative delay after 22 failures.
        var seconds = Math.Pow(2, failures);
        return TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.FromMinutes(5).TotalSeconds));
    }

    private Queue CreateQueue() => new(RequestEscalationWorker.QueueName, new QueueOptions
    {
        Connection = new ConnectionOptions { Multiplexer = redis },
        DefaultJobOptions = new JobsOptions
        {
            Attempts = 3,
            Backoff = new BackoffOptions { Type = "exponential", Delay = 1000 },
            // Finished jobs must outlive any resend, or their ID stops blocking duplicates.
            RemoveOnComplete = new KeepJobs { Age = (int)TimeSpan.FromDays(1).TotalSeconds },
            RemoveOnFail = new KeepJobs { Age = (int)TimeSpan.FromDays(7).TotalSeconds },
        },
    });

    private async Task SendWaitingEventsAsync(Queue queue, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        var events = await db.OutboxEvents
            .Where(e => e.SentAt == null)
            .OrderBy(e => e.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        if (events.Count == 0)
        {
            return;
        }

        foreach (var outboxEvent in events)
        {
            // Count from when it happened, so time spent waiting in the outbox doesn't add to the delay.
            var delay = outboxEvent.OccurredAt + escalation.Value.Delay - time.GetUtcNow();

            await queue.AddAsync(
                outboxEvent.Type,
                new RequestEscalationJob(outboxEvent.PropertyId, outboxEvent.SubjectId),
                new JobsOptions
                {
                    JobId = outboxEvent.Id.ToString(),
                    Delay = (int)Math.Max(0, delay.TotalMilliseconds),
                });
            outboxEvent.SentAt = time.GetUtcNow();
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
