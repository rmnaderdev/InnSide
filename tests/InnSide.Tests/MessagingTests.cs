using InnSide.Contracts.Messaging;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InnSide.Tests;

/// <summary>
/// Messaging (Phase 5). Tests share the demo hotel and run in parallel, so tests that write use
/// conversations of their own.
/// </summary>
public sealed class MessagingTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_demo_hotel_has_an_all_staff_channel_and_one_for_each_department()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        // The app seeded on startup. Seeding again only fills in what's missing, so it adds no channels.
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken);

        var propertyId = await db.Properties
            .Where(p => p.Name == DemoData.PropertyName)
            .Select(p => p.Id)
            .SingleAsync(CancellationToken);
        using var _ = scope.ServiceProvider.GetRequiredService<TenantContext>().BeginScope(propertyId);

        var channels = await db.Conversations
            .Where(c => c.Kind != ConversationKind.Direct)
            .Select(c => new { c.Kind, Department = c.Department == null ? null : c.Department.Name })
            .ToListAsync(CancellationToken);

        Assert.Equal(5, channels.Count);
        Assert.Single(channels, c => c.Kind == ConversationKind.AllStaff && c.Department == null);
        Assert.Equal(
            ["Front desk", "Housekeeping", "Maintenance", "Management"],
            channels.Where(c => c.Kind == ConversationKind.Department).Select(c => c.Department).Order());
    }

    [Fact]
    public async Task A_property_cant_have_two_conversations_with_the_same_key()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var organizationId = await db.Properties
            .Where(p => p.Id == other.PropertyId)
            .Select(p => p.OrganizationId)
            .SingleAsync(CancellationToken);

        // Keys only have to be unique within a property, so the other hotel can have its own All staff channel...
        db.Conversations.Add(AllStaffChannel());
        await db.SaveChangesAsync(CancellationToken);

        // ...but not a second one.
        db.Conversations.Add(AllStaffChannel());
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_Conversations_PropertyId_Key", postgres.ConstraintName);

        Conversation AllStaffChannel() => new()
        {
            OrganizationId = organizationId,
            PropertyId = other.PropertyId,
            Kind = ConversationKind.AllStaff,
            Key = ConversationKeys.AllStaff,
        };
    }

    [Fact]
    public void A_direct_messages_key_is_the_same_whichever_person_starts_it()
    {
        var alex = Guid.NewGuid();
        var maria = Guid.NewGuid();

        Assert.Equal(ConversationKeys.Direct(alex, maria), ConversationKeys.Direct(maria, alex));
        Assert.NotEqual(ConversationKeys.Direct(alex, maria), ConversationKeys.Direct(alex, Guid.NewGuid()));
    }
}
