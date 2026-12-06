using InnSide.Contracts.ShiftLog;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.ShiftLog;

/// <summary>
/// A note in the shift log, handed from one shift to the next. It belongs to the shift it was
/// written on (and that shift's date), and is addressed to one department or to everyone.
/// </summary>
public sealed class ShiftNote : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid AuthorId { get; set; }

    public AppUser Author { get; set; } = null!;

    public Guid ShiftDefinitionId { get; set; }

    public ShiftDefinition Shift { get; set; } = null!;

    /// <summary>The date the shift started: a Night shift note at 2 AM belongs to the day before.</summary>
    public DateOnly ShiftDate { get; set; }

    /// <summary>The department it's addressed to, or null for everyone.</summary>
    public Guid? DepartmentId { get; set; }

    public Department? Department { get; set; }

    public required string Text { get; set; }

    public bool IsMustRead { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<ShiftNoteAcknowledgment> Acknowledgments { get; } = [];
}

/// <summary>Someone in a must-read note's audience tapped Acknowledge.</summary>
public sealed class ShiftNoteAcknowledgment : ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid ShiftNoteId { get; set; }

    public Guid UserId { get; set; }

    public AppUser User { get; set; } = null!;

    public DateTimeOffset AcknowledgedAt { get; set; }
}

internal sealed class ShiftNoteConfiguration : IEntityTypeConfiguration<ShiftNote>
{
    public void Configure(EntityTypeBuilder<ShiftNote> builder)
    {
        builder.Property(n => n.Text).HasMaxLength(ShiftNoteLimits.TextMaxLength);

        builder.HasIndex(n => new { n.PropertyId, n.CreatedAt });
        builder.HasIndex(n => new { n.PropertyId, n.ShiftDate });

        builder.HasOne(n => n.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Shift).WithMany().HasForeignKey(n => n.ShiftDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Department).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(n => n.Acknowledgments).WithOne().HasForeignKey(a => a.ShiftNoteId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ShiftNoteAcknowledgmentConfiguration : IEntityTypeConfiguration<ShiftNoteAcknowledgment>
{
    public void Configure(EntityTypeBuilder<ShiftNoteAcknowledgment> builder)
    {
        // One acknowledgment per person per note.
        builder.HasKey(a => new { a.ShiftNoteId, a.UserId });
        builder.HasOne(a => a.User).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
