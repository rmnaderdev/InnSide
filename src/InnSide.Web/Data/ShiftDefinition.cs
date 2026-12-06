using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

/// <summary>A named shift with start and end times in the property's local time, e.g. Night 23:00–7:00.</summary>
public sealed class ShiftDefinition : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public required string Name { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public int SortOrder { get; set; }
}

internal sealed class ShiftDefinitionConfiguration : IEntityTypeConfiguration<ShiftDefinition>
{
    public void Configure(EntityTypeBuilder<ShiftDefinition> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(50);
        builder.HasIndex(s => new { s.PropertyId, s.Name }).IsUnique();
    }
}
