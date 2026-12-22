using System.Net.Http.Json;
using System.Text.Json;
using BullMQ;
using InnSide.Contracts;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Features.Events;
using InnSide.Web.Features.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InnSide.Tests;

/// <summary>Requests that raise an outbox event, and the relay that turns it into a BullMQ job.</summary>
public sealed class JobQueueTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_urgent_request_becomes_exactly_one_delayed_job_even_if_its_event_is_sent_twice()
    {
        var request = await CreateRequestAsync(RequestPriority.Urgent);
        await using var queue = CreateQueue();

        var sent = await WaitUntilSentAsync(request.Id);
        await AssertSingleDelayedJobAsync(queue, sent, request.Id);

        // As if the app had stopped after adding the job but before marking the event sent.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<InnSideDbContext>().OutboxEvents
                .Where(e => e.Id == sent.Id)
                .ExecuteUpdateAsync(e => e.SetProperty(x => x.SentAt, (DateTimeOffset?)null), CancellationToken);
        }

        var resent = await WaitUntilSentAsync(request.Id);
        Assert.True(resent.SentAt > sent.SentAt);
        await AssertSingleDelayedJobAsync(queue, resent, request.Id);
    }

    [Fact]
    public async Task A_normal_request_raises_no_event()
    {
        var request = await CreateRequestAsync(RequestPriority.Normal);

        // The event is saved with the request, so it would already be here.
        Assert.Empty(await GetEventsAsync(request.Id));
    }

    private static async Task AssertSingleDelayedJobAsync(Queue queue, OutboxEvent outboxEvent, Guid requestId)
    {
        var jobs = (await queue.GetDelayedAsync(0, -1))
            .Where(j => ((JsonElement)j.Data!).Deserialize<RequestEscalationJob>(JsonSerializerOptions.Web)!.RequestId == requestId);

        var job = Assert.Single(jobs);
        Assert.Equal(outboxEvent.Id.ToString(), job.Id);
        Assert.Equal(OutboxEventTypes.RequestCreated, job.Name);
    }

    private async Task<OutboxEvent> WaitUntilSentAsync(Guid requestId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        while (true)
        {
            var outboxEvent = Assert.Single(await GetEventsAsync(requestId));
            if (outboxEvent.SentAt is not null)
            {
                return outboxEvent;
            }

            await Task.Delay(100, timeout.Token);
        }
    }

    private async Task<List<OutboxEvent>> GetEventsAsync(Guid requestId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InnSideDbContext>().OutboxEvents.AsNoTracking()
            .Where(e => e.SubjectId == requestId)
            .ToListAsync(CancellationToken);
    }

    private Queue CreateQueue() => new(RequestEscalationWorker.QueueName, new QueueOptions
    {
        Connection = ConnectionOptions.FromString(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("redis")!),
    });

    private async Task<RequestSummaryDto> CreateRequestAsync(RequestPriority priority)
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var departments = await alex.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);

        using var response = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix, new CreateRequestDto
        {
            DepartmentId = departments!.Single(d => d.Name == "Housekeeping").Id,
            Title = $"Job queue test {Guid.NewGuid()}",
            Priority = priority,
        }, CancellationToken);

        Assert.True(response.IsSuccessStatusCode, $"Creating the request returned {response.StatusCode}.");
        return (await response.Content.ReadFromJsonAsync<RequestDetailDto>(CancellationToken))!.Request;
    }
}
