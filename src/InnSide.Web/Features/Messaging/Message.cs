using InnSide.Contracts.Messaging;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Messaging;

/// <summary>A message in a conversation. Its sender can delete it, but nobody can edit it.</summary>
public sealed class Message : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid ConversationId { get; set; }

    public Guid SenderId { get; set; }

    public AppUser Sender { get; set; } = null!;

    public required string Text { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When its sender deleted it, or null. The row and its text stay in case of an audit, so
    /// anything that returns messages must leave out a deleted one's text.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }
}

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.Property(m => m.Text).HasMaxLength(MessageLimits.TextMaxLength);

        // A conversation's latest message, paging back through it, and counting what's unread all go by time.
        builder.HasIndex(m => new { m.ConversationId, m.CreatedAt });

        builder.HasOne(m => m.Sender).WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.Restrict);
    }
}
