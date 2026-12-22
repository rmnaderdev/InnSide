using InnSide.Web.Features.Push;
using InnSide.Web.Features.Requests;
using StackExchange.Redis;

namespace InnSide.Web.Features.Events;

public static class JobQueueRegistration
{
    /// <summary>
    /// Adds the outbox relay and the job workers when there's a "redis" connection string.
    /// Without one, the app runs as normal: events are saved, but nothing reacts to them.
    /// </summary>
    public static void AddJobQueue(this WebApplicationBuilder builder)
    {
        if (builder.Configuration.GetConnectionString("redis") is not { Length: > 0 } connectionString)
        {
            return;
        }

        var options = ConfigurationOptions.Parse(connectionString);
        // Start even if Redis is down; the connection keeps retrying by itself.
        options.AbortOnConnectFail = false;

        builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        builder.Services.Configure<RequestEscalationOptions>(builder.Configuration.GetSection(RequestEscalationOptions.SectionName));
        builder.Services.AddHostedService<OutboxRelay>();
        builder.Services.AddHostedService<RequestEscalationWorker>();
        builder.AddPush();
    }
}
