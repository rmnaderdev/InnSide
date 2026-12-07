using InnSide.Contracts.Messaging;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// A channel or a direct message. Each property has an All staff channel and a channel per
/// department, and everyone there can read and post in all of them. A direct message is between
/// two people, and only they can see it.
/// </summary>
public sealed class Conversation : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public ConversationKind Kind { get; set; }

    /// <summary>
    /// Which conversation this is within the property, e.g. "all-staff" (see <see cref="ConversationKeys"/>).
    /// It's unique, so a property can't end up with two channels for one department, or two direct
    /// messages between the same two people.
    /// </summary>
    public required string Key { get; set; }

    /// <summary>The department, for a department channel; null otherwise. The channel is named after it.</summary>
    public Guid? DepartmentId { get; set; }

    public Department? Department { get; set; }

    /// <summary>
    /// For a direct message, its two people: the only ones who can see it. Channels are open to
    /// everyone without a member row, so a channel only has rows for the people who have read it.
    /// </summary>
    public List<ConversationMember> Members { get; } = [];

    public List<Message> Messages { get; } = [];
}

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    /// <summary>The unique index on (property, key). Code that adds a conversation can tell from it that one already exists.</summary>
    public const string KeyIndexName = "IX_Conversations_PropertyId_Key";

    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.Key).HasMaxLength(100);
        builder.HasIndex(c => new { c.PropertyId, c.Key }).IsUnique().HasDatabaseName(KeyIndexName);

        builder.HasOne(c => c.Department).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Members).WithOne().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Messages).WithOne().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}
