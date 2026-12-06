using InnSide.Contracts.ShiftLog;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.ShiftLog;

/// <summary>
/// A note in the shift log, filed under the shift it was written on and addressed to one
/// department or to everyone. Must-read notes stay pinned for each reader until they acknowledge them.
/// </summary>
public sealed class ShiftNote : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid ShiftDefinitionId { get; set; }

    public ShiftDefinition ShiftDefinition { get; set; } = null!;

    /// <summary>The date the shift started, in the property's time zone. A 2 AM Night note belongs to the day before.</summary>
    public DateOnly ShiftDate { get; set; }

    /// <summary>Null when the note is for everyone.</summary>
    public Guid? AudienceDepartmentId { get; set; }

    public Department? AudienceDepartment { get; set; }

    public required string Text { get; set; }

    public bool IsMustRead { get; set; }

    public Guid AuthorId { get; set; }

    public AppUser Author { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public List<ShiftNoteAcknowledgment> Acknowledgments { get; } = [];
}

internal sealed class ShiftNoteConfiguration : IEntityTypeConfiguration<ShiftNote>
{
    public void Configure(EntityTypeBuilder<ShiftNote> builder)
    {
        builder.Property(n => n.Text).HasMaxLength(ShiftNoteLimits.TextMaxLength);

        // The log filters by time ("Last 24 hours") or by shift date.
        builder.HasIndex(n => new { n.PropertyId, n.CreatedAt });
        builder.HasIndex(n => new { n.PropertyId, n.ShiftDate });

        builder.HasOne(n => n.ShiftDefinition).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.AudienceDepartment).WithMany().HasForeignKey(n => n.AudienceDepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(n => n.Acknowledgments).WithOne().HasForeignKey(a => a.ShiftNoteId).OnDelete(DeleteBehavior.Cascade);
    }
}
