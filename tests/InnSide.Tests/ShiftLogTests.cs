using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Properties;
using InnSide.Contracts.ShiftLog;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Properties;

namespace InnSide.Tests;

/// <summary>
/// The shift log (Phase 4). Tests share the demo hotel, so each checks notes by id or by their
/// seeded text, never by counting the log, and none of them acknowledges the seeded must-read note.
/// </summary>
public sealed class ShiftLogTests(InnSideAppFactory factory)
{
    private const string MustReadText = "Guest in 211 reported a leaking faucet around 2 AM.";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Last_nights_notes_are_seeded_with_the_must_read_one_acknowledged_by_dave_and_jordan()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var log = await GetLogAsync(alex, new ShiftNoteQuery(Days: 3));

        var seeded = DemoData.ShiftNotes.Select(n => Assert.Single(log, l => l.Text == n.Text)).ToList();
        var mustRead = Assert.Single(seeded, n => n.IsMustRead);
        Assert.StartsWith(MustReadText, mustRead.Text);
        Assert.Equal(("Sam", "Night"), (mustRead.Author.DisplayName, mustRead.Shift.Name));
        Assert.Null(mustRead.Audience);
        Assert.Equal(["Dave", "Jordan"], mustRead.Acknowledgments.Select(a => a.User.DisplayName));
        Assert.Equal(4, mustRead.AudienceCount); // Alex, Maria, Dave and Jordan: everyone but Sam

        // Night and Swing notes share a shift date: the Swing shift, then the Night after it.
        Assert.Single(seeded.Select(n => n.ShiftDate).Distinct());

        // 2:14 AM is past midnight, so it's the day after the shift date at the property.
        var local = PropertyTime.ToLocal(mustRead.CreatedAt, DemoData.TimeZoneId);
        Assert.Equal((mustRead.ShiftDate.AddDays(1), new TimeOnly(2, 14)), (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local)));
        Assert.All(seeded, n => Assert.True(n.CreatedAt < DateTimeOffset.UtcNow, "Seeded notes are in the past."));
    }

    [Fact]
    public async Task Last_nights_must_read_note_waits_for_the_next_shift_until_they_acknowledge_it()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        using var sam = await factory.CreateSignedInClientAsync("sam");

        Assert.Contains(await GetMustReadAsync(alex), n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal));
        Assert.Contains(await GetMustReadAsync(maria), n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal));

        // Dave already acknowledged it, and Sam wrote it.
        Assert.DoesNotContain(await GetMustReadAsync(dave), n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal));
        Assert.DoesNotContain(await GetMustReadAsync(sam), n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_new_note_is_filed_under_the_shift_running_now()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var before = PropertyTime.ShiftAt(DateTimeOffset.UtcNow, DemoData.TimeZoneId, DemoShifts);

        var note = await CreateAsync(alex, $"Note {Guid.NewGuid():N}");

        var after = PropertyTime.ShiftAt(DateTimeOffset.UtcNow, DemoData.TimeZoneId, DemoShifts);
        Assert.Contains((note.Shift.Name, note.ShiftDate), new[] { before, after }.Select(s => (s!.Value.Shift.Name, s.Value.ShiftDate)));
        Assert.Equal(("Alex", false), (note.Author.DisplayName, note.IsMustRead));
        Assert.Null(note.Audience);

        var log = await GetLogAsync(alex, new ShiftNoteQuery());
        Assert.Contains(log, n => n.Id == note.Id);
    }

    [Fact]
    public async Task A_must_read_note_for_one_department_waits_only_for_that_department()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");

        var note = await CreateAsync(alex, $"Restock carts {Guid.NewGuid():N}", housekeeping, mustRead: true);

        Assert.Equal(("Housekeeping", 1), (note.Audience?.Name, note.AudienceCount));
        Assert.Contains(await GetMustReadAsync(maria), n => n.Id == note.Id);
        Assert.DoesNotContain(await GetMustReadAsync(alex), n => n.Id == note.Id);
        Assert.DoesNotContain(await GetMustReadAsync(jordan), n => n.Id == note.Id);

        var acknowledged = await PostOkAsync(maria, ApiRoutes.ShiftNotes.Acknowledge(note.Id));
        Assert.Equal("Maria", Assert.Single(acknowledged.Acknowledgments).User.DisplayName);
        Assert.DoesNotContain(await GetMustReadAsync(maria), n => n.Id == note.Id);

        // Acknowledging again changes nothing.
        var again = await PostOkAsync(maria, ApiRoutes.ShiftNotes.Acknowledge(note.Id));
        Assert.Single(again.Acknowledgments);
    }

    [Fact]
    public async Task Only_the_audience_can_acknowledge_and_only_must_read_notes()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");
        var mustRead = await CreateAsync(alex, $"Housekeeping only {Guid.NewGuid():N}", housekeeping, mustRead: true);
        var plain = await CreateAsync(alex, $"Just a note {Guid.NewGuid():N}");

        await AssertProblemAsync(dave, ApiRoutes.ShiftNotes.Acknowledge(mustRead.Id), HttpStatusCode.Forbidden);
        await AssertProblemAsync(alex, ApiRoutes.ShiftNotes.Acknowledge(mustRead.Id), HttpStatusCode.Forbidden);
        await AssertProblemAsync(dave, ApiRoutes.ShiftNotes.Acknowledge(plain.Id), HttpStatusCode.Conflict);
        await AssertProblemAsync(dave, ApiRoutes.ShiftNotes.Acknowledge(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_log_filters_by_shift_department_and_date()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");
        var shiftDate = (await GetLogAsync(alex, new ShiftNoteQuery(Days: 3))).Single(n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal)).ShiftDate;

        var night = await GetLogAsync(alex, new ShiftNoteQuery(Days: 3, Shift: "Night"));
        Assert.All(night, n => Assert.Equal("Night", n.Shift.Name));
        Assert.Contains(night, n => n.Text.StartsWith("108 left early", StringComparison.Ordinal));

        // Notes to everyone are for Housekeeping too; notes to other departments aren't.
        var forHousekeeping = await GetLogAsync(alex, new ShiftNoteQuery(Days: 3, DepartmentId: housekeeping));
        Assert.All(forHousekeeping, n => Assert.True(n.Audience is null || n.Audience.Id == housekeeping));
        Assert.Contains(forHousekeeping, n => n.Text.StartsWith("Lobby restroom", StringComparison.Ordinal));
        Assert.Contains(forHousekeeping, n => n.Text.StartsWith("Fire alarm test", StringComparison.Ordinal));

        var onDate = await GetLogAsync(alex, new ShiftNoteQuery(Date: shiftDate));
        Assert.All(onDate, n => Assert.Equal(shiftDate, n.ShiftDate));
        Assert.All(DemoData.ShiftNotes, seeded => Assert.Contains(onDate, n => n.Text == seeded.Text));
    }

    [Fact]
    public async Task Notes_need_text_and_a_department_at_this_property()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");

        using var empty = await alex.PostAsJsonAsync(ApiRoutes.ShiftNotes.Prefix, new CreateShiftNoteDto { Text = "  " }, CancellationToken);
        using var unknownDepartment = await alex.PostAsJsonAsync(ApiRoutes.ShiftNotes.Prefix,
            new CreateShiftNoteDto { Text = "Hello", DepartmentId = Guid.NewGuid() }, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownDepartment.StatusCode);
    }

    [Fact]
    public async Task New_notes_and_acknowledgments_arrive_live()
    {
        await using var mariaLive = await factory.ListenForShiftNoteEventsAsync("maria");
        await using var alexLive = await factory.ListenForShiftNoteEventsAsync("alex");
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var housekeeping = await DepartmentIdAsync(alex, "Housekeeping");

        var note = await CreateAsync(alex, $"Live {Guid.NewGuid():N}", housekeeping, mustRead: true);

        var created = await mariaLive.WaitForAsync(e => e.Note.Id == note.Id && e.Change == ShiftNoteChange.Created);
        Assert.True(created.Note.IsMustRead);

        await PostOkAsync(maria, ApiRoutes.ShiftNotes.Acknowledge(note.Id));
        var acknowledged = await alexLive.WaitForAsync(e => e.Note.Id == note.Id && e.Change == ShiftNoteChange.Acknowledged);
        Assert.Equal("Maria", Assert.Single(acknowledged.Note.Acknowledgments).User.DisplayName);
    }

    [Fact]
    public async Task The_log_stays_within_the_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var mustRead = (await GetMustReadAsync(alex)).First(n => n.Text.StartsWith(MustReadText, StringComparison.Ordinal));

        Assert.Empty(await GetLogAsync(olivia, new ShiftNoteQuery(Days: ShiftNoteLimits.MaxDays)));
        Assert.Empty(await GetMustReadAsync(olivia));
        await AssertProblemAsync(olivia, ApiRoutes.ShiftNotes.Acknowledge(mustRead.Id), HttpStatusCode.NotFound);

        // The other hotel has no shifts set up, so there's no shift to file a note under.
        using var create = await olivia.PostAsJsonAsync(ApiRoutes.ShiftNotes.Prefix, new CreateShiftNoteDto { Text = "Hello" }, CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
    }

    private static readonly ShiftDto[] DemoShifts =
        DemoData.Shifts.Select(s => new ShiftDto(s.Name, s.Start, s.End)).ToArray();

    private static async Task<List<ShiftNoteDto>> GetLogAsync(HttpClient client, ShiftNoteQuery query) =>
        await client.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.Prefix + query.ToQueryString(), CancellationToken)
            ?? throw new InvalidOperationException("No log.");

    private static async Task<List<ShiftNoteDto>> GetMustReadAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<ShiftNoteDto>>(ApiRoutes.ShiftNotes.MustRead, CancellationToken)
            ?? throw new InvalidOperationException("No list.");

    private static async Task<ShiftNoteDto> CreateAsync(HttpClient client, string text, Guid? departmentId = null, bool mustRead = false)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.ShiftNotes.Prefix,
            new CreateShiftNoteDto { Text = text, DepartmentId = departmentId, IsMustRead = mustRead }, CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<ShiftNoteDto>(CancellationToken) ?? throw new InvalidOperationException("No body.");
    }

    private static async Task<ShiftNoteDto> PostOkAsync(HttpClient client, string uri)
    {
        using var response = await client.PostAsync(uri, content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<ShiftNoteDto>(CancellationToken) ?? throw new InvalidOperationException("No body.");
    }

    private static async Task AssertProblemAsync(HttpClient client, string uri, HttpStatusCode expected)
    {
        using var response = await client.PostAsync(uri, content: null, CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<Guid> DepartmentIdAsync(HttpClient client, string name)
    {
        var departments = await client.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);
        return departments!.Single(d => d.Name == name).Id;
    }
}
