using System.Net.Http.Json;
using System.Text.Json;
using BullMQ;
using InnSide.Contracts;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Events;
using InnSide.Web.Features.Push;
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

    [Fact]
    public async Task An_unclaimed_request_is_pushed_to_the_people_who_should_step_in()
    {
        var jordan = await RegisterPhoneAsync("jordan");
        var maria = await RegisterPhoneAsync("maria");
        var alex = await RegisterPhoneAsync("alex");
        var dave = await RegisterPhoneAsync("dave");
        var offShift = await RegisterPhoneAsync("maria", lastSeen: TimeSpan.FromHours(13));
        var request = await CreateRequestAsync(RequestPriority.Urgent);

        await RunJobNowAsync(request.Id);

        // A manager, the department it's for, and the sender.
        foreach (var phone in new[] { jordan, maria, alex })
        {
            Assert.Equal(JobState.Completed, await WaitForPushAsync(request.Id, phone));
            var message = Assert.Single(factory.Firebase.SentTo(phone.InstallationId));
            var notification = message.GetProperty("notification");
            Assert.Equal("Urgent request unclaimed", notification.GetProperty("title").GetString());
            Assert.Equal("Housekeeping", notification.GetProperty("body").GetString());
            Assert.Equal($"/requests/{request.Number}", message.GetProperty("data").GetProperty(PushNotifications.PathKey).GetString());
            Assert.DoesNotContain(request.Title, message.GetRawText());

            var sentAt = message.GetProperty("android").GetProperty("notification").GetProperty("event_time").GetDateTimeOffset();
            Assert.Equal(DateTimeOffset.UtcNow, sentAt, TimeSpan.FromMinutes(1));
        }

        // Pushes are queued before the escalation job completes, so these never will be.
        await using var queue = CreatePushQueue();
        Assert.Null(await queue.GetJobAsync(PushJobId(request.Id, dave)));
        Assert.Null(await queue.GetJobAsync(PushJobId(request.Id, offShift)));
    }

    [Fact]
    public async Task Pushes_are_retried_and_phones_that_are_gone_are_forgotten()
    {
        var gone = await RegisterPhoneAsync("maria");
        var flaky = await RegisterPhoneAsync("maria");
        factory.Firebase.Gone[gone.InstallationId] = true;
        factory.Firebase.FailOnce[flaky.InstallationId] = true;
        var request = await CreateRequestAsync(RequestPriority.Urgent);

        await RunJobNowAsync(request.Id);

        Assert.Equal(JobState.Completed, await WaitForPushAsync(request.Id, gone));
        Assert.False(await PhoneExistsAsync(gone));

        Assert.Equal(JobState.Completed, await WaitForPushAsync(request.Id, flaky));
        Assert.Single(factory.Firebase.SentTo(flaky.InstallationId));
        Assert.True(await PhoneExistsAsync(flaky));
    }

    [Fact]
    public async Task A_push_is_dropped_if_the_phone_has_changed_hands()
    {
        var phone = await RegisterPhoneAsync("dave");
        var requestId = Guid.NewGuid();
        await using var queue = CreatePushQueue();

        // Queued for Maria, but Dave has signed in on the phone since.
        await queue.AddAsync(
            "test",
            new PushJob(phone.PropertyId, phone.Id, Guid.NewGuid(), "For Maria", "Housekeeping", "/requests/1"),
            new JobsOptions { JobId = PushJobId(requestId, phone) });

        Assert.Equal(JobState.Completed, await WaitForPushAsync(requestId, phone));
        Assert.Empty(factory.Firebase.SentTo(phone.InstallationId));
    }

    private static string PushJobId(Guid requestId, PushDevice phone) => $"{requestId}-{phone.Id}";

    private Queue CreatePushQueue() => new(PushWorker.QueueName, new QueueOptions
    {
        Connection = ConnectionOptions.FromString(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("redis")!),
    });

    /// <summary>Signs in on a new phone and registers it, as if the app was last opened <paramref name="lastSeen"/> ago.</summary>
    private async Task<PushDevice> RegisterPhoneAsync(string userName, TimeSpan lastSeen = default)
    {
        var installationId = $"test-{Guid.NewGuid():N}";
        using var client = await factory.CreateSignedInClientAsync(userName);
        using var response = await client.PutAsync(ApiRoutes.PushDevices.ById(installationId), null, CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"Registering the phone returned {response.StatusCode}.");

        return await InDemoHotelAsync(async db =>
        {
            var device = await db.PushDevices.SingleAsync(d => d.InstallationId == installationId, CancellationToken);
            device.LastSeenAt -= lastSeen;
            await db.SaveChangesAsync(CancellationToken);
            return device;
        });
    }

    private Task<bool> PhoneExistsAsync(PushDevice phone) =>
        InDemoHotelAsync(db => db.PushDevices.AnyAsync(d => d.Id == phone.Id, CancellationToken));

    private async Task<T> InDemoHotelAsync<T>(Func<InnSideDbContext, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var propertyId = await db.Properties.Where(p => p.Name == DemoData.PropertyName).Select(p => p.Id).SingleAsync(CancellationToken);
        using var _ = factory.Services.GetRequiredService<TenantContext>().BeginScope(propertyId);
        return await action(db);
    }

    /// <summary>Waits until the phone's push job has finished, and returns how it ended.</summary>
    private async Task<JobState> WaitForPushAsync(Guid requestId, PushDevice phone)
    {
        await using var queue = CreatePushQueue();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (true)
        {
            var state = await queue.GetJobStateAsync(PushJobId(requestId, phone));
            if (state is JobState.Completed or JobState.Failed)
            {
                return state;
            }

            await Task.Delay(100, timeout.Token);
        }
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
