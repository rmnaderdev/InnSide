using InnSide.Contracts.Properties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

/// <summary>A room ("305") or an area ("Lobby") that requests and room updates can point at.</summary>
public sealed class Location : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public LocationKind Kind { get; set; }

    /// <summary>The room number for rooms, or the area's name.</summary>
    public required string Name { get; set; }

    /// <summary>The floor a room is on. Null for areas.</summary>
    public int? Floor { get; set; }

    public int SortOrder { get; set; }
}

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.Property(l => l.Name).HasMaxLength(100);
        builder.Property(l => l.Kind).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(l => new { l.PropertyId, l.Name }).IsUnique();
    }
}
