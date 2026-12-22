using System.Reflection;
using InnSide.Web.Features.Events;
using InnSide.Web.Features.Messaging;
using InnSide.Web.Features.Push;
using InnSide.Web.Features.Requests;
using InnSide.Web.Features.Rooms;
using InnSide.Web.Features.ShiftLog;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace InnSide.Web.Data;

/// <summary>
/// The application's EF Core context. Identity's user tables live here too.
/// InnSide has no roles (permissions are a department plus a manager flag),
/// so it derives from <see cref="IdentityUserContext{TUser, TKey}"/>.
/// </summary>
public sealed class InnSideDbContext(DbContextOptions<InnSideDbContext> options)
    : IdentityUserContext<AppUser, Guid>(options)
{
    /// <summary>The name of the global query filter that scopes tenant-owned rows to one property.</summary>
    public const string TenantFilter = "Tenant";

    private static readonly MethodInfo ConfigureTenantOwnedMethod =
        typeof(InnSideDbContext).GetMethod(nameof(ConfigureTenantOwned), BindingFlags.NonPublic | BindingFlags.Instance)!;

    // TenantContext is a singleton, so it is safe to keep across pooled leases of this context.
    private TenantContext? _tenant;

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Property> Properties => Set<Property>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<ShiftDefinition> ShiftDefinitions => Set<ShiftDefinition>();

    public DbSet<Request> Requests => Set<Request>();

    public DbSet<RequestComment> RequestComments => Set<RequestComment>();

    public DbSet<RoomUpdate> RoomUpdates => Set<RoomUpdate>();

    public DbSet<ShiftNote> ShiftNotes => Set<ShiftNote>();

    public DbSet<ShiftNoteAcknowledgment> ShiftNoteAcknowledgments => Set<ShiftNoteAcknowledgment>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

    public DbSet<PushDevice> PushDevices => Set<PushDevice>();

    /// <summary>
    /// Read by the tenant query filters each time a query runs. See <see cref="TenantContext"/>
    /// for why this comes from a service lookup instead of the constructor.
    /// </summary>
    private Guid? CurrentPropertyId => (_tenant ??= this.GetService<TenantContext>()).PropertyId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Entity configurations sit next to their entities: the shared tenant model in Data/,
        // and each feature's own entities in Features/<Feature>/.
        builder.ApplyConfigurationsFromAssembly(typeof(InnSideDbContext).Assembly);

        var tenantOwnedTypes = builder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(typeof(ITenantOwned).IsAssignableFrom)
            .ToList();

        foreach (var clrType in tenantOwnedTypes)
        {
            ConfigureTenantOwnedMethod.MakeGenericMethod(clrType).Invoke(this, [builder]);
        }
    }

    private void ConfigureTenantOwned<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantOwned
    {
        var entity = builder.Entity<TEntity>();

        entity.HasOne<Organization>().WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Property>().WithMany().HasForeignKey(e => e.PropertyId).OnDelete(DeleteBehavior.Restrict);

        if (typeof(TEntity) == typeof(AppUser))
        {
            // Identity looks users up before anyone is signed in: at sign-in, and when it
            // revalidates the cookie. With no tenant, users stay visible so those lookups work.
            // Every API endpoint other than sign-in requires a signed-in user, so feature code
            // always runs with a tenant and sees only its own property's users.
            entity.HasQueryFilter(TenantFilter, e => CurrentPropertyId == null || e.PropertyId == CurrentPropertyId);
        }
        else
        {
            // With no tenant, this matches nothing: reads are scoped or empty, never cross-property.
            entity.HasQueryFilter(TenantFilter, e => e.PropertyId == CurrentPropertyId);
        }
    }
}
