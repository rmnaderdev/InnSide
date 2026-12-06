using InnSide.Contracts.Rooms;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Rooms;

/// <summary>
/// One update to a room: a status ("Ready"), a note ("Early check-in at 11, please prioritize"),
/// or both. Updates are never edited, so a room's updates are also its history.
/// </summary>
public sealed class RoomUpdate : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    /// <summary>The room. Areas don't take updates.</summary>
    public Guid LocationId { get; set; }

    /// <summary>Null for a note-only update, which leaves the room's status as it was.</summary>
    public RoomStatus? Status { get; set; }

    public string? Note { get; set; }

    public Guid AuthorId { get; set; }

    public AppUser Author { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }
}

internal sealed class RoomUpdateConfiguration : IEntityTypeConfiguration<RoomUpdate>
{
    public void Configure(EntityTypeBuilder<RoomUpdate> builder)
    {
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(u => u.Note).HasMaxLength(RoomLimits.NoteMaxLength);

        // A room's history, newest first, and its latest update for the board.
        builder.HasIndex(u => new { u.LocationId, u.CreatedAt });

        builder.HasOne<Location>().WithMany().HasForeignKey(u => u.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
