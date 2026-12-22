using BullMQ;
using StackExchange.Redis;

namespace InnSide.Web.Features.Events;

public static class JobQueues
{
    /// <summary>
    /// Opens a queue to add jobs to. It borrows the shared connection, so there's nothing to close.
    /// Don't keep one that failed: if its first connection fails, it never recovers.
    /// </summary>
    public static Queue Open(string name, IConnectionMultiplexer redis) => new(name, new QueueOptions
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
}
