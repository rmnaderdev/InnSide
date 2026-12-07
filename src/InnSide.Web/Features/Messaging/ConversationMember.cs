using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// Someone in a conversation, and how far they've read it. A direct message has a row for each of
/// its two people from the start. A channel gets a row the first time someone reads it.
/// </summary>
public sealed class ConversationMember : ITenantOwned
{
    public Guid ConversationId { get; set; }

    public Guid UserId { get; set; }

    public AppUser User { get; set; } = null!;

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    /// <summary>
    /// When they last read the conversation: messages from other people after this are unread.
    /// Null if they never have, which means the same as having no row: everything from other people is unread.
    /// </summary>
    public DateTimeOffset? LastReadAt { get; set; }
}

internal sealed class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    /// <summary>Violated when two requests add someone's first read position in a channel at the same moment.</summary>
    public const string KeyName = "PK_ConversationMembers";

    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        // One row per person per conversation. The key also answers "how far has this person read it?".
        builder.HasKey(m => new { m.ConversationId, m.UserId }).HasName(KeyName);

        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
