using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.ShiftLog;

/// <summary>Someone acknowledged a must-read note. Each person acknowledges a note once.</summary>
public sealed class ShiftNoteAcknowledgment : ITenantOwned
{
    public Guid ShiftNoteId { get; set; }

    public Guid UserId { get; set; }

    public AppUser User { get; set; } = null!;

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public DateTimeOffset AcknowledgedAt { get; set; }
}

internal sealed class ShiftNoteAcknowledgmentConfiguration : IEntityTypeConfiguration<ShiftNoteAcknowledgment>
{
    /// <summary>Violated when two taps acknowledge the same note at once.</summary>
    public const string KeyName = "PK_ShiftNoteAcknowledgments";

    public void Configure(EntityTypeBuilder<ShiftNoteAcknowledgment> builder)
    {
        // The key also answers "has this user acknowledged this note?".
        builder.HasKey(a => new { a.ShiftNoteId, a.UserId }).HasName(KeyName);

        builder.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
