using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

/// <summary>
/// One hotel. It is the tenant boundary: every tenant-owned row carries its id.
/// Properties themselves aren't filtered; feature code reads the user's own property by id.
/// </summary>
public sealed class Property
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Organization Organization { get; set; } = null!;

    public required string Name { get; set; }

    /// <summary>IANA time zone id, e.g. <c>America/New_York</c>. Times are stored in UTC and shown in this zone.</summary>
    public required string TimeZoneId { get; set; }
}

internal sealed class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> builder)
    {
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.TimeZoneId).HasMaxLength(64);
        builder.HasIndex(p => new { p.OrganizationId, p.Name }).IsUnique();
        builder.HasOne(p => p.Organization).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
