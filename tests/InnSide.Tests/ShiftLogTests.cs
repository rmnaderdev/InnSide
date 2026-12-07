using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Properties;
using InnSide.Contracts.ShiftLog;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Properties;

namespace InnSide.Tests;

/// <summary>
/// The shift log (Phase 4). Tests share the demo hotel and run in parallel, so each test that writes
/// uses notes of its own, and none acknowledges the seeded must-read note the seed test checks.
/// </summary>
public sealed class ShiftLogTests(InnSideAppFactory factory)
{
    private const string SeededMustReadStart = "Guest in 211 reported a leaking faucet";

    private static readonly TimeZoneInfo PropertyZone = TimeZoneInfo.FindSystemTimeZoneById(DemoData.TimeZoneId);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Last_nights_must_read_note_waits_for_everyone_who_hasnt_acknowledged_it()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        using var sam = await factory.CreateSignedInClientAsync("sam");

        var note = Assert.Single(await GetMustReadAsync(alex), n => n.Text.StartsWith(SeededMustReadStart, StringComparison.Ordinal));
        Assert.Equal(("Sam", "Night", true), (note.Author.DisplayName, note.Shift.Name, note.IsMustRead));
        Assert.Null(note.Audience);

        // "Dave and Jordan · 2 of 4 acknowledged": everyone but Sam, who wrote it.
        Assert.Equal(["Dave", "Jordan"], note.Acknowledgments.Select(a => a.User.DisplayName));
        Assert.Equal(4, note.AudienceSize);

        // Written at 2:14 AM, so it belongs to the Night shift that started the day before.
        var local = TimeZoneInfo.ConvertTime(note.CreatedAt, PropertyZone).DateTime;
        Assert.Equal(new TimeOnly(2, 14), TimeOnly.FromDateTime(local));
        Assert.Equal(DateOnly.FromDateTime(local).AddDays(-1), note.ShiftDate);

        Assert.Contains(await GetMustReadAsync(maria), n => n.Id == note.Id);
        Assert.DoesNotContain(await GetMustReadAsync(dave), n => n.Id == note.Id);
        Assert.DoesNotContain(await GetMustReadAsync(jordan), n => n.Id == note.Id);
        Assert.DoesNotContain(await GetMustReadAsync(sam), n => n.Id == note.Id);
    }

    [Fact]
    public async Task Last_nights_notes_are_filed_under_their_shifts_newest_first()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var seeded = (await GetLogAsync(alex, ""))
            .Where(n => DemoData.ShiftNotes.Any(s => s.Text == n.Text))
            .ToList();

        // 4:40, 3:05 and 2:14 AM on the Night shift, then 9:30 and 6:15 PM on the Swing shift before it.
        Assert.Equal(["Night", "Night", "Night", "Swing", "Swing"], seeded.Select(n => n.Shift.Name));
        Assert.Equal(["Sam", "Sam", "Sam", "Jordan", "Alex"], seeded.Select(n => n.Author.DisplayName));
        Assert.Single(seeded.Select(n => n.ShiftDate).Distinct());
        Assert.Equal(["Housekeeping", "Front desk", null, null, "Maintenance"], seeded.Select(n => n.Audience?.Name));
        Assert.Equal([false, false, true, false, false], seeded.Select(n => n.IsMustRead));
    }

    [Fact]
    public async Task A_new_note_is_filed_under_the_shift_running_now()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var maintenance = await GetDepartmentAsync(alex, "Maintenance");
        var text = Unique("Ice machine on 2 is quiet again");
        var before = DateTimeOffset.UtcNow;

        var note = await CreateOkAsync(alex, new CreateShiftNoteDto { AudienceDepartmentId = maintenance.Id, Text = $"  {text}  " });

        Assert.Equal(text, note.Text);
        Assert.Equal(("Alex", "Maintenance", false), (note.Author.DisplayName, note.Audience?.Name, note.IsMustRead));
        Assert.Empty(note.Acknowledgments);
        Assert.Equal(1, note.AudienceSize); // Dave
        Assert.InRange(note.CreatedAt, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));

        var expected = PropertyTime.CurrentShift(note.CreatedAt, DemoData.TimeZoneId, ShiftScheduleTests.DemoShifts);
        Assert.Equal(expected?.Shift, note.Shift);
        Assert.Equal(expected?.ShiftDate, note.ShiftDate);
    }

    [Fact]
    public async Task A_note_needs_text_that_fits_and_an_audience_from_the_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");

        using var blank = await PostNoteAsync(alex, new CreateShiftNoteDto { Text = "   " });
        using var tooLong = await PostNoteAsync(alex, new CreateShiftNoteDto { Text = new string('x', ShiftNoteLimits.TextMaxLength + 1) });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var text = Unique("For another hotel");
        using var otherDepartment = await PostNoteAsync(alex, new CreateShiftNoteDto { AudienceDepartmentId = other.DepartmentId, Text = text });
        await AssertProblemAsync(otherDepartment, HttpStatusCode.BadRequest, "Choose who it's for");
        Assert.DoesNotContain(await GetLogAsync(alex, ""), n => n.Text == text);
    }

    [Fact]
    public async Task Acknowledging_a_must_read_note_records_who_and_when()
    {
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var housekeeping = await GetDepartmentAsync(jordan, "Housekeeping");
        var note = await CreateOkAsync(jordan, new CreateShiftNoteDto
        {
            AudienceDepartmentId = housekeeping.Id,
            Text = Unique("Inspection walk at 10, floors 2 and 3"),
            IsMustRead = true,
        });
        Assert.Equal(1, note.AudienceSize); // Maria
        Assert.Contains(await GetMustReadAsync(maria), n => n.Id == note.Id);

        var acknowledged = await AcknowledgeOkAsync(maria, note.Id);

        var acknowledgment = Assert.Single(acknowledged.Acknowledgments);
        Assert.Equal("Maria", acknowledgment.User.DisplayName);
        Assert.InRange(acknowledgment.AcknowledgedAt, note.CreatedAt, DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.DoesNotContain(await GetMustReadAsync(maria), n => n.Id == note.Id);

        // A second tap changes nothing.
        var again = await AcknowledgeOkAsync(maria, note.Id);
        Assert.Equal(acknowledgment, Assert.Single(again.Acknowledgments));
    }

    [Fact]
    public async Task Only_the_notes_audience_can_acknowledge_it()
    {
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var housekeeping = await GetDepartmentAsync(jordan, "Housekeeping");
        var forHousekeeping = await CreateOkAsync(jordan, new CreateShiftNoteDto
        {
            AudienceDepartmentId = housekeeping.Id,
            Text = Unique("New carts arrive Tuesday"),
            IsMustRead = true,
        });
        var notMustRead = await CreateOkAsync(jordan, new CreateShiftNoteDto { Text = Unique("Holiday schedule draft is posted") });

        await AssertProblemAsync(await AcknowledgeAsync(jordan, forHousekeeping.Id), HttpStatusCode.Forbidden, "You wrote this note");
        await AssertProblemAsync(await AcknowledgeAsync(alex, forHousekeeping.Id), HttpStatusCode.Forbidden, "another department");
        await AssertProblemAsync(await AcknowledgeAsync(alex, notMustRead.Id), HttpStatusCode.Conflict, "Only must-read notes");
        await AssertProblemAsync(await AcknowledgeAsync(alex, Guid.NewGuid()), HttpStatusCode.NotFound, "doesn't exist");

        // Nobody's acknowledgment was recorded, so it's still waiting for Maria.
        var stillPending = Assert.Single(await GetMustReadAsync(maria), n => n.Id == forHousekeeping.Id);
        Assert.Empty(stillPending.Acknowledgments);
    }

    [Fact]
    public async Task The_log_filters_by_department_shift_date_and_time()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var maintenance = await GetDepartmentAsync(alex, "Maintenance");
        var housekeeping = await GetDepartmentAsync(alex, "Housekeeping");
        var toMaintenance = await CreateOkAsync(alex, new CreateShiftNoteDto { AudienceDepartmentId = maintenance.Id, Text = Unique("Pool gate sticks") });
        var toEveryone = await CreateOkAsync(alex, new CreateShiftNoteDto { Text = Unique("Parking lot lights are out") });
        var toHousekeeping = await CreateOkAsync(alex, new CreateShiftNoteDto { AudienceDepartmentId = housekeeping.Id, Text = Unique("Laundry is short on pillowcases") });
        Guid[] all = [toMaintenance.Id, toEveryone.Id, toHousekeeping.Id];

        // A department sees its own notes and notes to everyone.
        Assert.Equal([toMaintenance.Id, toEveryone.Id], await GetMineAsync($"departmentId={maintenance.Id}"));

        var shift = toMaintenance.Shift.Name;
        var otherShift = ShiftScheduleTests.DemoShifts.First(s => s.Name != shift).Name;
        Assert.Equal(all, await GetMineAsync($"shift={shift}"));
        Assert.Empty(await GetMineAsync($"shift={otherShift}"));

        var date = toMaintenance.ShiftDate;
        Assert.Equal(all, await GetMineAsync($"date={date:yyyy-MM-dd}"));
        Assert.Empty(await GetMineAsync($"date={date.AddDays(-1):yyyy-MM-dd}"));

        Assert.Equal(all, await GetMineAsync($"since={Since(toMaintenance.CreatedAt)}"));
        Assert.Empty(await GetMineAsync($"since={Since(DateTimeOffset.UtcNow.AddMinutes(1))}"));

        // Filters combine.
        Assert.Equal([toEveryone.Id, toHousekeeping.Id], await GetMineAsync($"departmentId={housekeeping.Id}&shift={shift}&date={date:yyyy-MM-dd}"));

        // This test's notes in the order they were written (the log lists them newest first).
        async Task<List<Guid>> GetMineAsync(string query) =>
            (await GetLogAsync(alex, query)).Select(n => n.Id).Where(all.Contains).Reverse().ToList();
    }

    [Fact]
    public async Task Shift_notes_from_another_property_are_invisible()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var demoNote = Assert.Single(await GetMustReadAsync(alex), n => n.Text.StartsWith(SeededMustReadStart, StringComparison.Ordinal));

        Assert.Empty(await GetLogAsync(olivia, ""));
        Assert.Empty(await GetMustReadAsync(olivia));
        await AssertProblemAsync(await AcknowledgeAsync(olivia, demoNote.Id), HttpStatusCode.NotFound, "doesn't exist");

        // Her hotel has no shifts set up, so there's no shift to file a note under.
        using var created = await PostNoteAsync(olivia, new CreateShiftNoteDto { Text = Unique("Hello from Hilltop") });
        await AssertProblemAsync(created, HttpStatusCode.Conflict, "No shift is running");
    }

    [Fact]
    public async Task New_notes_and_acknowledgments_reach_the_property_live()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var alexLive = await factory.ListenForShiftNoteEventsAsync("alex");
        await using var oliviaLive = await factory.ListenForShiftNoteEventsAsync(other.UserName);
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var me = await maria.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken);

        var note = await CreateOkAsync(jordan, new CreateShiftNoteDto { Text = Unique("Fire alarm test moved to Tuesday"), IsMustRead = true });

        var created = await alexLive.WaitForAsync(e => e.Note.Id == note.Id && e.Change == ShiftNoteChange.Created);
        Assert.Equal(note.Author.Id, created.ActorId);
        Assert.True(created.Note.IsPendingFor(me!.Id, me.Department.Id));

        await AcknowledgeOkAsync(maria, note.Id);

        var acknowledged = await alexLive.WaitForAsync(e => e.Note.Id == note.Id && e.Change == ShiftNoteChange.Acknowledged);
        Assert.Equal(me.Id, acknowledged.ActorId);
        Assert.Equal(["Maria"], acknowledged.Note.Acknowledgments.Select(a => a.User.DisplayName));
        Assert.False(acknowledged.Note.IsPendingFor(me.Id, me.Department.Id));

        // Once Alex has both, the server has sent them everywhere they're going.
        Assert.False(oliviaLive.HasReceived(e => e.Note.Id == note.Id));
    }

    [Fact]
    public async Task The_shift_log_needs_a_signed_in_user()
    {
        using var anonymous = factory.CreateCookieClient();

        using var log = await anonymous.GetAsync(ApiRoutes.ShiftNotes.Prefix, CancellationToken);
        using var mustRead = await anonymous.GetAsync(ApiRoutes.ShiftNotes.MustRead, CancellationToken);
        using var create = await PostNoteAsync(anonymous, new CreateShiftNoteDto { Text = "Hello" });
        using var acknowledge = await anonymous.PostAsync(ApiRoutes.ShiftNotes.Acknowledge(Guid.NewGuid()), null, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, log.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, mustRead.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, acknowledge.StatusCode);
    }

    /// <summary>Note text no other test (or test run) will write.</summary>
    private static string Unique(string text) => $"{text} ({Guid.NewGuid().ToString("N")[..8]})";

    private static string Since(DateTimeOffset value) => Uri.EscapeDataString(value.ToString("O"));

    private static async Task<DepartmentDto> GetDepartmentAsync(HttpClient client, string name)
    {
        var departments = await client.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);
        return Assert.Single(departments!, d => d.Name == name);
    }

    private static async Task<List<ShiftNoteDto>> GetLogAsync(HttpClient client, string query) =>
        await client.GetFromJsonAsync<List<ShiftNoteDto>>($"{ApiRoutes.ShiftNotes.Prefix}?{query}", CancellationToken) ?? [];

    private static async Task<List<ShiftNoteDto>> GetMustReadAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.MustRead, CancellationToken) ?? [];

    private static Task<HttpResponseMessage> PostNoteAsync(HttpClient client, CreateShiftNoteDto note) =>
        client.PostAsJsonAsync(ApiRoutes.ShiftNotes.Prefix, note, CancellationToken);

    private static async Task<ShiftNoteDto> CreateOkAsync(HttpClient client, CreateShiftNoteDto note)
    {
        using var response = await PostNoteAsync(client, note);
        return await ReadOkAsync(response);
    }

    private static Task<HttpResponseMessage> AcknowledgeAsync(HttpClient client, Guid id) =>
        client.PostAsync(ApiRoutes.ShiftNotes.Acknowledge(id), null, CancellationToken);

    private static async Task<ShiftNoteDto> AcknowledgeOkAsync(HttpClient client, Guid id)
    {
        using var response = await AcknowledgeAsync(client, id);
        return await ReadOkAsync(response);
    }

    private static async Task<ShiftNoteDto> ReadOkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var note = await response.Content.ReadFromJsonAsync<ShiftNoteDto>(CancellationToken);
        Assert.NotNull(note);
        return note;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detailContains)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(CancellationToken);
            Assert.Contains(detailContains, problem?.Detail);
        }
    }

    private sealed record ProblemBody(string? Detail);
}
