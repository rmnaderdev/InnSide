using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Push;

/// <summary>
/// A phone that gets push notifications for the person signed in on it. Hotels share phones, so a
/// phone has one row, which moves to whoever signed in last.
/// </summary>
public sealed class PushDevice : ITenantOwned
{
    public const int InstallationIdMaxLength = 200;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid UserId { get; set; }

    public AppUser User { get; set; } = null!;

    /// <summary>The Firebase Installation ID, which says which phone to send to.</summary>
    public required string InstallationId { get; set; }

    /// <summary>When the app last registered: at sign-in, and each time it opens.</summary>
    public DateTimeOffset LastSeenAt { get; set; }
}

internal sealed class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> builder)
    {
        builder.Property(d => d.InstallationId).HasMaxLength(PushDevice.InstallationIdMaxLength);

        // Unique everywhere, not per property: PushDeviceService's upsert relies on it.
        builder.HasIndex(d => d.InstallationId).IsUnique();
        builder.HasOne(d => d.User).WithMany().OnDelete(DeleteBehavior.Cascade);
    }
}
