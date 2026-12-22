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

    [Fact]
    public async Task An_urgent_request_nobody_claimed_is_announced_when_its_job_comes_due()
    {
        await using var jordan = await factory.ListenForOverdueRequestsAsync("jordan");
        var request = await CreateRequestAsync(RequestPriority.Urgent);

        await RunJobNowAsync(request.Id);

        var overdue = await jordan.WaitForAsync(r => r.Id == request.Id);
        Assert.Equal(RequestStatus.Open, overdue.Status);
        Assert.Equal("Housekeeping", overdue.Department.Name);
    }

    [Fact]
    public async Task A_claimed_request_is_not_announced()
    {
        await using var jordan = await factory.ListenForOverdueRequestsAsync("jordan");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var claimed = await CreateRequestAsync(RequestPriority.Urgent);
        using var response = await maria.PostAsync(ApiRoutes.Requests.Claim(claimed.Number), null, CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"Claiming the request returned {response.StatusCode}.");

        await RunJobNowAsync(claimed.Id);

        // Events arrive in order. Once a later request is announced, the claimed one would have been too.
        var unclaimed = await CreateRequestAsync(RequestPriority.Urgent);
        await RunJobNowAsync(unclaimed.Id);
        var first = await jordan.WaitForAsync(r => r.Id == claimed.Id || r.Id == unclaimed.Id);
        Assert.Equal(unclaimed.Id, first.Id);
    }

    /// <summary>Skips the rest of the job's delay and waits for the worker to finish it.</summary>
    private async Task RunJobNowAsync(Guid requestId)
    {
        var sent = await WaitUntilSentAsync(requestId);
        await using var queue = CreateQueue();
        var job = await queue.GetJobAsync(sent.Id.ToString());
        await job!.PromoteAsync();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (await queue.GetJobStateAsync(job.Id!) != JobState.Completed)
        {
            await Task.Delay(100, timeout.Token);
        }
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
