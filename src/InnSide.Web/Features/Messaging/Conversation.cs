using InnSide.Contracts.Messaging;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// A channel (all staff, or one department's) or a direct message between two people. Everyone at
/// the property can read and post in channels; only the two members can see a direct message.
/// </summary>
public sealed class Conversation : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public ConversationKind Kind { get; set; }

    /// <summary>
    /// Unique per property, so a channel or a direct message is never created twice: see
    /// <see cref="ConversationKeys"/>.
    /// </summary>
    public required string Key { get; set; }

    /// <summary>For a department channel.</summary>
    public Guid? DepartmentId { get; set; }

    public Department? Department { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Who has read it and up to when. For a direct message, its two people. Channels are open to
    /// everyone, so a channel member row only records how far someone has read.
    /// </summary>
    public List<ConversationMember> Members { get; } = [];

    public List<Message> Messages { get; } = [];
}

public sealed class ConversationMember : ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid ConversationId { get; set; }

    public Guid UserId { get; set; }

    public AppUser User { get; set; } = null!;

    /// <summary>The newest message they've seen, by time; null if they've never opened it.</summary>
    public DateTimeOffset? LastReadAt { get; set; }
}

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
}

/// <summary>The <see cref="Conversation.Key"/> for each kind of conversation.</summary>
public static class ConversationKeys
{
    public const string AllStaff = "all-staff";

    public static string Department(Guid departmentId) => $"department:{departmentId}";

    /// <summary>The same for both people, whoever starts it.</summary>
    public static string Direct(Guid a, Guid b) =>
        a.CompareTo(b) < 0 ? $"direct:{a}:{b}" : $"direct:{b}:{a}";
}

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Key).HasMaxLength(100);
        builder.HasIndex(c => new { c.PropertyId, c.Key }).IsUnique();

        builder.HasOne(c => c.Department).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Members).WithOne().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Messages).WithOne().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.HasKey(m => new { m.ConversationId, m.UserId });
        builder.HasIndex(m => m.UserId);
        builder.HasOne(m => m.User).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.Property(m => m.Text).HasMaxLength(MessageLimits.TextMaxLength);
        builder.HasIndex(m => new { m.ConversationId, m.CreatedAt });
        builder.HasOne(m => m.Sender).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
