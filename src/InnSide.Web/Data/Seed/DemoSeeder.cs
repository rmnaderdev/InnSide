using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;
using InnSide.Web.Features.Messaging;
using InnSide.Web.Features.Properties;
using InnSide.Web.Features.Requests;
using InnSide.Web.Features.Rooms;
using InnSide.Web.Features.ShiftLog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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
        await ChannelSetup.EnsureChannelsAsync(db, property, time.GetUtcNow(), cancellationToken);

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

    private async Task EnsureUsersAsync(Property property, Dictionary<DepartmentKind, Department> departments)
    {
        foreach (var demoUser in DemoData.Users)
        {
            if (await userManager.FindByNameAsync(demoUser.UserName) is not null)
            {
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

            var result = await userManager.CreateAsync(user, DemoData.Password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Couldn't seed demo user '{demoUser.UserName}': {string.Join(" ", result.Errors.Select(e => e.Description))}");
            }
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

        var users = await DemoUserIdsAsync(cancellationToken);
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

    /// <summary>Room updates have no natural key, so they're seeded once, into a property that has none.</summary>
    private async Task EnsureRoomUpdatesAsync(Property property, CancellationToken cancellationToken)
    {
        if (await db.RoomUpdates.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await DemoUserIdsAsync(cancellationToken);
        var rooms = await db.Locations
            .Where(l => l.Kind == LocationKind.Room)
            .ToDictionaryAsync(l => l.Name, l => l.Id, cancellationToken);
        var now = time.GetUtcNow();

        foreach (var seed in DemoData.RoomUpdates)
        {
            db.RoomUpdates.Add(new RoomUpdate
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                LocationId = rooms[seed.Room],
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
    /// Seeds the shift notes once, into a property that has none. The Night notes belong to the
    /// last Night shift that has ended ("last night"), and the Swing notes to the Swing shift
    /// before it, so every seeded time is in the past whenever the seed runs.
    /// </summary>
    private async Task EnsureShiftNotesAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        if (await db.ShiftNotes.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await DemoUserIdsAsync(cancellationToken);
        var shifts = await db.ShiftDefinitions.ToDictionaryAsync(s => s.Name, cancellationToken);
        var now = time.GetUtcNow();
        var localNow = PropertyTime.ToLocal(now, property.TimeZoneId);

        // Night of date N runs until its end time on N + 1.
        var night = shifts["Night"];
        var today = DateOnly.FromDateTime(localNow);
        var shiftDate = today.AddDays(TimeOnly.FromDateTime(localNow) >= night.EndTime ? -1 : -2);

        foreach (var seed in DemoData.ShiftNotes)
        {
            var shift = shifts[seed.Shift];
            var note = new ShiftNote
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                AuthorId = users[seed.Author],
                ShiftDefinitionId = shift.Id,
                ShiftDate = shiftDate,
                DepartmentId = seed.To is { } to ? departments[to].Id : null,
                Text = seed.Text,
                IsMustRead = seed.MustRead,
                CreatedAt = At(shift, seed.At),
            };

            foreach (var acknowledgment in seed.AcknowledgedBy ?? [])
            {
                var at = PropertyTime.ToUtc(shiftDate.AddDays(1).ToDateTime(acknowledgment.At), property.TimeZoneId);
                note.Acknowledgments.Add(new ShiftNoteAcknowledgment
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    UserId = users[acknowledgment.UserName],
                    AcknowledgedAt = at < now ? at : now,
                });
            }

            db.ShiftNotes.Add(note);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo shift notes for {ShiftDate}", DemoData.ShiftNotes.Count, shiftDate);

        // A clock time on the shift: past midnight on a shift that crosses it is the next day.
        DateTimeOffset At(ShiftDefinition shift, TimeOnly clock)
        {
            var date = shift.EndTime < shift.StartTime && clock < shift.EndTime ? shiftDate.AddDays(1) : shiftDate;
            return PropertyTime.ToUtc(date.ToDateTime(clock), property.TimeZoneId);
        }
    }

    /// <summary>
    /// Seeds the messages once, into a property that has none. "Today" is the seed's morning: today
    /// once the latest of today's seeded times has passed, otherwise yesterday, so nothing is in
    /// the future. Every demo user has read every conversation, except where a message is marked unread.
    /// </summary>
    private async Task EnsureMessagesAsync(
        Property property, Dictionary<DepartmentKind, Department> departments, CancellationToken cancellationToken)
    {
        if (await db.Messages.AnyAsync(cancellationToken))
        {
            return;
        }

        var users = await DemoUserIdsAsync(cancellationToken);
        var channels = await db.Conversations
            .Where(c => c.Kind != ConversationKind.Direct)
            .Include(c => c.Members)
            .ToDictionaryAsync(c => c.Key, cancellationToken);
        var directs = new Dictionary<string, Conversation>();
        var now = time.GetUtcNow();
        var localNow = PropertyTime.ToLocal(now, property.TimeZoneId);
        var latestToday = DemoData.Messages.Where(m => m.DaysAgo == 0).Max(m => m.At);
        var today = DateOnly.FromDateTime(localNow).AddDays(TimeOnly.FromDateTime(localNow) > latestToday ? 0 : -1);

        foreach (var seed in DemoData.Messages)
        {
            var conversation = seed.To is { } to ? Direct(seed.From, to)
                : seed.Department is { } department ? channels[ConversationKeys.Department(departments[department].Id)]
                : channels[ConversationKeys.AllStaff];
            var sentAt = PropertyTime.ToUtc(today.AddDays(-seed.DaysAgo).ToDateTime(seed.At), property.TimeZoneId);

            conversation.Messages.Add(new Message
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                SenderId = users[seed.From],
                Text = seed.Text,
                CreatedAt = sentAt,
            });

            if (seed.UnreadByRecipient && seed.To is { } recipient)
            {
                conversation.Members.Single(m => m.UserId == users[recipient]).LastReadAt = sentAt.AddSeconds(-1);
            }
        }

        // Everyone has read the channels up to now.
        foreach (var channel in channels.Values)
        {
            foreach (var userId in users.Values.Where(id => channel.Members.All(m => m.UserId != id)))
            {
                channel.Members.Add(NewMember(userId, now));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo messages", DemoData.Messages.Count);

        Conversation Direct(string a, string b)
        {
            var key = ConversationKeys.Direct(users[a], users[b]);
            if (!directs.TryGetValue(key, out var conversation))
            {
                conversation = new Conversation
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    Kind = ConversationKind.Direct,
                    Key = key,
                    CreatedAt = now,
                };
                conversation.Members.Add(NewMember(users[a], now));
                conversation.Members.Add(NewMember(users[b], now));
                db.Conversations.Add(conversation);
                directs[key] = conversation;
            }

            return conversation;
        }

        ConversationMember NewMember(Guid userId, DateTimeOffset lastReadAt) => new()
        {
            OrganizationId = property.OrganizationId,
            PropertyId = property.Id,
            UserId = userId,
            LastReadAt = lastReadAt,
        };
    }

    private async Task<Dictionary<string, Guid>> DemoUserIdsAsync(CancellationToken cancellationToken)
    {
        var userNames = DemoData.Users.Select(u => u.UserName).ToList();
        return await db.Users
            .Where(u => userNames.Contains(u.UserName!))
            .ToDictionaryAsync(u => u.UserName!, u => u.Id, cancellationToken);
    }
}
