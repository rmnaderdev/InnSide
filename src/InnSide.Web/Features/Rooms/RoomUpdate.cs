using InnSide.Contracts.Rooms;
using InnSide.Web.Data;
using InnSide.Web.Features.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Rooms;

/// <summary>
/// One update one department posts about a room, e.g. "Ready" from Housekeeping or a note from
/// the front desk. Updates are only ever added; the room's state is its latest ones.
/// </summary>
public sealed class RoomUpdate : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid LocationId { get; set; }

    public Location Location { get; set; } = null!;

    /// <summary>Null for a note-only update, which keeps the room's previous status.</summary>
    public RoomStatus? Status { get; set; }

    public string? Note { get; set; }

    public Guid AuthorId { get; set; }

    public AppUser Author { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The Maintenance request posted along with a Needs maintenance update.</summary>
    public Guid? RequestId { get; set; }

    public Request? Request { get; set; }
}

internal sealed class RoomUpdateConfiguration : IEntityTypeConfiguration<RoomUpdate>
{
    public void Configure(EntityTypeBuilder<RoomUpdate> builder)
    {
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(u => u.Note).HasMaxLength(RoomUpdateLimits.NoteMaxLength);

        // The board reads each room's latest update, and its latest one with a status.
        builder.HasIndex(u => new { u.PropertyId, u.LocationId, u.CreatedAt });

        builder.HasOne(u => u.Location).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Request).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
