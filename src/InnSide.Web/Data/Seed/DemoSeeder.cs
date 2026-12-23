using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Messaging;
using InnSide.Web.Features.Properties;
using InnSide.Web.Features.Requests;
using InnSide.Web.Features.Rooms;
using InnSide.Web.Features.ShiftLog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InnSide.Web.Data.Seed;

/// <summary>
/// Seeds the demo hotel on startup. Every step checks what already exists, so running it
/// again (or after a later phase adds more steps) only fills in what's missing.
/// </summary>
public sealed class DemoSeeder(
    InnSideDbContext db,
    UserManager<AppUser> userManager,
    TenantContext tenant,
    IHostEnvironment environment,
    IOptions<DemoOptions> demo,
    TimeProvider time,
    ILogger<DemoSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var property = await EnsurePropertyAsync(cancellationToken);

        // Nobody is signed in at startup, so run as the demo property for the filtered reads below.
        using var _ = tenant.BeginScope(property.Id);

        var departments = await EnsureDepartmentsAsync(property, cancellationToken);
        await EnsureLocationsAsync(property, cancellationToken);
        await EnsureShiftsAsync(property, cancellationToken);
        await EnsureChannelsAsync(property, departments, cancellationToken);

        // History needs the demo users, so it's seeded only where they are.
        if (environment.IsDevelopment() || environment.IsEnvironment("Demo"))
        {
            await EnsureUsersAsync(property, departments);
            await EnsureRequestsAsync(property, departments, cancellationToken);
            await EnsureRoomUpdatesAsync(property, cancellationToken);
            await EnsureShiftNotesAsync(property, departments, cancellationToken);
            await EnsureMessagesAsync(property, departments, cancellationToken);
        }
    }

    private async Task<Property> EnsurePropertyAsync(CancellationToken cancellationToken)
    {
        var organization = await db.Organizations
            .SingleOrDefaultAsync(o => o.Name == DemoData.OrganizationName, cancellationToken);
        if (organization is null)
        {
            organization = new Organization { Name = DemoData.OrganizationName };
            db.Organizations.Add(organization);
        }

        var property = await db.Properties
            .SingleOrDefaultAsync(p => p.OrganizationId == organization.Id && p.Name == DemoData.PropertyName, cancellationToken);
        if (property is null)
        {
            property = new Property
            {
                Organization = organization,
                Name = DemoData.PropertyName,
                TimeZoneId = DemoData.TimeZoneId,
            };
            db.Properties.Add(property);
            logger.LogInformation("Seeding demo property {Property}", DemoData.PropertyName);
        }

        await db.SaveChangesAsync(cancellationToken);
        return property;
    }

    private async Task<Dictionary<DepartmentKind, Department>> EnsureDepartmentsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.Departments.ToDictionaryAsync(d => d.Name, cancellationToken);

        for (var i = 0; i < DemoData.Departments.Count; i++)
        {
            var (name, kind) = DemoData.Departments[i];
            if (!existing.ContainsKey(name))
            {
                var department = new Department
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    Name = name,
                    Kind = kind,
                    SortOrder = i,
                };
                db.Departments.Add(department);
                existing[name] = department;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return existing.Values.ToDictionary(d => d.Kind);
    }

    private async Task EnsureLocationsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.Locations.Select(l => l.Name).ToHashSetAsync(cancellationToken);
        var sortOrder = 0;

        foreach (var floor in DemoData.Floors)
        {
            for (var room = 1; room <= DemoData.RoomsPerFloor; room++)
            {
                AddIfMissing($"{floor}{room:00}", LocationKind.Room, floor, sortOrder++);
            }
        }

        foreach (var area in DemoData.Areas)
        {
            AddIfMissing(area, LocationKind.Area, floor: null, sortOrder++);
        }

        await db.SaveChangesAsync(cancellationToken);

        void AddIfMissing(string name, LocationKind kind, int? floor, int order)
        {
            if (existing.Contains(name))
            {
                return;
            }

            db.Locations.Add(new Location
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Kind = kind,
                Name = name,
                Floor = floor,
                SortOrder = order,
            });
        }
    }

    private async Task EnsureShiftsAsync(Property property, CancellationToken cancellationToken)
    {
        var existing = await db.ShiftDefinitions.Select(s => s.Name).ToHashSetAsync(cancellationToken);

        for (var i = 0; i < DemoData.Shifts.Count; i++)
        {
            var (name, start, end) = DemoData.Shifts[i];
            if (!existing.Contains(name))
            {
                db.ShiftDefinitions.Add(new ShiftDefinition
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    Name = name,
                    StartTime = start,
                    EndTime = end,
                    SortOrder = i,
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The channels every property has: All staff, and one for each department. Everyone at the
    /// property can read and post in them, so they start with no members.
    /// </summary>
    private async Task EnsureChannelsAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        var existing = await db.Conversations.Select(c => c.Key).ToHashSetAsync(cancellationToken);

        AddIfMissing(ConversationKeys.AllStaff, ConversationKind.AllStaff, departmentId: null);
        foreach (var department in departments.Values)
        {
            AddIfMissing(ConversationKeys.Department(department.Id), ConversationKind.Department, department.Id);
        }

        await db.SaveChangesAsync(cancellationToken);

        void AddIfMissing(string key, ConversationKind kind, Guid? departmentId)
        {
            if (existing.Contains(key))
            {
                return;
            }

            db.Conversations.Add(new Conversation
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Kind = kind,
                Key = key,
                DepartmentId = departmentId,
            });
        }
    }

    private async Task EnsureUsersAsync(Property property, Dictionary<DepartmentKind, Department> departments)
    {
        foreach (var demoUser in DemoData.Users)
        {
            if (await userManager.FindByNameAsync(demoUser.UserName) is { } existing)
            {
                await EnsurePasswordAsync(existing);
                continue;
            }

            var user = new AppUser
            {
                UserName = demoUser.UserName,
                DisplayName = demoUser.DisplayName,
                JobTitle = demoUser.JobTitle,
                IsManager = demoUser.IsManager,
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                DepartmentId = departments[demoUser.Department].Id,
            };

            var result = await userManager.CreateAsync(user, demo.Value.Password is { Length: > 0 } password ? password : DemoData.Password);
            ThrowIfFailed(result, demoUser.UserName);
        }
    }

    /// <summary>Changes the user's password to <see cref="DemoOptions.Password"/>, if that's set and different.</summary>
    private async Task EnsurePasswordAsync(AppUser user)
    {
        if (demo.Value.Password is not { Length: > 0 } password || await userManager.CheckPasswordAsync(user, password))
        {
            return;
        }

        // If the new password is refused, the app doesn't start, and the old one no longer works.
        ThrowIfFailed(await userManager.RemovePasswordAsync(user), user.UserName!);
        ThrowIfFailed(await userManager.AddPasswordAsync(user, password), user.UserName!);
        logger.LogInformation("Changed the password of demo user {UserName}", user.UserName);
    }

    private static void ThrowIfFailed(IdentityResult result, string userName)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Couldn't seed demo user '{userName}': {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }

    private async Task EnsureRequestsAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        var existing = await db.Requests.Select(r => r.Number).ToHashSetAsync(cancellationToken);
        var missing = DemoData.Requests.Where(r => !existing.Contains(r.Number)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        var users = await GetDemoUserIdsAsync(cancellationToken);
        var locations = await db.Locations.ToDictionaryAsync(l => l.Name, l => l.Id, cancellationToken);
        var now = time.GetUtcNow();

        foreach (var seed in missing)
        {
            var claimedById = seed.ClaimedBy is null ? (Guid?)null : users[seed.ClaimedBy];
            var request = new Request
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Number = seed.Number,
                Title = seed.Title,
                Details = seed.Details,
                Priority = seed.Priority,
                Status = seed.Status,
                DepartmentId = departments[seed.To].Id,
                LocationId = seed.Location is null ? null : locations[seed.Location],
                CreatedById = users[seed.From],
                CreatedAt = now - seed.CreatedAgo,
                ClaimedById = claimedById,
                ClaimedAt = now - seed.ClaimedAgo,
                CompletedById = seed.Status == RequestStatus.Done ? claimedById : null,
                CompletedAt = now - seed.CompletedAgo,
            };

            foreach (var comment in seed.Comments ?? [])
            {
                request.Comments.Add(new RequestComment
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    AuthorId = users[comment.Author],
                    Text = comment.Text,
                    CreatedAt = now - comment.Ago,
                });
            }

            db.Requests.Add(request);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo requests", missing.Count);
    }

    /// <summary>Room updates have no natural key, so they're seeded only into a property that has none yet.</summary>
    private async Task EnsureRoomUpdatesAsync(Property property, CancellationToken cancellationToken)
    {
        if (await db.RoomUpdates.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await GetDemoUserIdsAsync(cancellationToken);
        var locations = await db.Locations.ToDictionaryAsync(l => l.Name, l => l.Id, cancellationToken);
        var now = time.GetUtcNow();

        foreach (var seed in DemoData.RoomUpdates)
        {
            db.RoomUpdates.Add(new RoomUpdate
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                LocationId = locations[seed.Room],
                Status = seed.Status,
                Note = seed.Note,
                AuthorId = users[seed.Author],
                CreatedAt = now - seed.Ago,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo room updates", DemoData.RoomUpdates.Count);
    }

    /// <summary>
    /// Shift notes have no natural key either, so they're seeded only into a property that has none
    /// yet. Their times are relative to last night, and each one is filed under the shift running
    /// when it was written, the same way the app files new notes.
    /// </summary>
    private async Task EnsureShiftNotesAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        if (await db.ShiftNotes.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await GetDemoUserIdsAsync(cancellationToken);
        var shifts = await db.ShiftDefinitions
            .Select(s => new { s.Id, Shift = new ShiftDto(s.Name, s.StartTime, s.EndTime) })
            .ToListAsync(cancellationToken);
        var lastNight = LastNightDate(time.GetUtcNow(), property.TimeZoneId);

        foreach (var seed in DemoData.ShiftNotes)
        {
            var createdAt = PropertyTime.ToUtc(lastNight.AddDays(seed.Day).ToDateTime(seed.At), property.TimeZoneId);
            var shift = PropertyTime.CurrentShift(createdAt, property.TimeZoneId, shifts.Select(s => s.Shift))
                ?? throw new InvalidOperationException($"No demo shift covers {seed.At} for the note by {seed.Author}.");

            var note = new ShiftNote
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                ShiftDefinitionId = shifts.Single(s => s.Shift == shift.Shift).Id,
                ShiftDate = shift.ShiftDate,
                AudienceDepartmentId = seed.To is { } to ? departments[to].Id : null,
                Text = seed.Text,
                IsMustRead = seed.IsMustRead,
                AuthorId = users[seed.Author],
                CreatedAt = createdAt,
            };

            foreach (var acknowledgment in seed.Acknowledgments ?? [])
            {
                note.Acknowledgments.Add(new ShiftNoteAcknowledgment
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    UserId = users[acknowledgment.User],
                    AcknowledgedAt = createdAt + acknowledgment.After,
                });
            }

            db.ShiftNotes.Add(note);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo shift notes", DemoData.ShiftNotes.Count);
    }

    /// <summary>
    /// The messages from docs/DESIGN.md, in the channels and in new direct messages. Messages have
    /// no natural key either, so they're seeded only into a property that has none yet. Everyone
    /// has read what's seeded, except the direct messages marked unread.
    /// </summary>
    private async Task EnsureMessagesAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        if (await db.Messages.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await GetDemoUserIdsAsync(cancellationToken);
        var channels = await db.Conversations
            .Where(c => c.Kind != ConversationKind.Direct)
            .ToDictionaryAsync(c => c.Key, cancellationToken);
        var now = time.GetUtcNow();
        var today = MessageDay(now, property.TimeZoneId);

        foreach (var seed in DemoData.ChannelMessages)
        {
            var key = seed.Channel is { } kind ? ConversationKeys.Department(departments[kind].Id) : ConversationKeys.AllStaff;
            channels[key].Messages.Add(NewMessage(users[seed.From], seed.DaysAgo, seed.At, seed.Text));
        }

        // Channels need no members to be seen. These rows only record that everyone has read them.
        foreach (var channel in channels.Values)
        {
            foreach (var userId in users.Values)
            {
                channel.Members.Add(NewMember(userId, lastReadAt: now));
            }
        }

        foreach (var seed in DemoData.DirectMessages)
        {
            var (from, to) = (users[seed.From], users[seed.To]);
            var conversation = new Conversation
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Kind = ConversationKind.Direct,
                Key = ConversationKeys.Direct(from, to),
            };
            conversation.Members.Add(NewMember(from, lastReadAt: now));
            conversation.Members.Add(NewMember(to, lastReadAt: seed.IsUnread ? null : now));
            conversation.Messages.Add(NewMessage(from, seed.DaysAgo, seed.At, seed.Text));
            db.Conversations.Add(conversation);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Seeded {Count} demo messages", DemoData.ChannelMessages.Count + DemoData.DirectMessages.Count);

        Message NewMessage(Guid senderId, int daysAgo, TimeOnly at, string text) => new()
        {
            OrganizationId = property.OrganizationId,
            PropertyId = property.Id,
            SenderId = senderId,
            Text = text,
            CreatedAt = PropertyTime.ToUtc(today.AddDays(-daysAgo).ToDateTime(at), property.TimeZoneId),
        };

        ConversationMember NewMember(Guid userId, DateTimeOffset? lastReadAt) => new()
        {
            OrganizationId = property.OrganizationId,
            PropertyId = property.Id,
            UserId = userId,
            LastReadAt = lastReadAt,
        };
    }

    /// <summary>
    /// The date the seeded messages call "today": today once the latest of today's messages (7:52 AM)
    /// is past at the property, otherwise yesterday, so seeded messages are never in the future.
    /// </summary>
    private static DateOnly MessageDay(DateTimeOffset now, string timeZoneId)
    {
        var latestToday = DemoData.ChannelMessages.Where(m => m.DaysAgo == 0).Select(m => m.At)
            .Concat(DemoData.DirectMessages.Where(m => m.DaysAgo == 0).Select(m => m.At))
            .Max();
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime;
        var today = DateOnly.FromDateTime(local);

        return TimeOnly.FromDateTime(local) >= latestToday ? today : today.AddDays(-1);
    }

    /// <summary>
    /// The date the latest Night shift that has ended started on. During the day that's yesterday;
    /// while a Night shift is still running it's the night before, so seeded notes are never in the future.
    /// </summary>
    private static DateOnly LastNightDate(DateTimeOffset now, string timeZoneId)
    {
        var nightEnd = DemoData.Shifts.Single(s => s.Name == "Night").End;
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime;
        var today = DateOnly.FromDateTime(local);

        return TimeOnly.FromDateTime(local) >= nightEnd ? today.AddDays(-1) : today.AddDays(-2);
    }

    /// <summary>The demo users' ids, by username.</summary>
    private async Task<Dictionary<string, Guid>> GetDemoUserIdsAsync(CancellationToken cancellationToken)
    {
        var userNames = DemoData.Users.Select(u => u.UserName).ToList();
        return await db.Users
            .Where(u => userNames.Contains(u.UserName!))
            .ToDictionaryAsync(u => u.UserName!, u => u.Id, cancellationToken);
    }
}
