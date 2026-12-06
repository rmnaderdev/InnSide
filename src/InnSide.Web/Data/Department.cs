using InnSide.Contracts.Properties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

public sealed class Department : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public required string Name { get; set; }

    public DepartmentKind Kind { get; set; }

    public int SortOrder { get; set; }
}

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.Property(d => d.Name).HasMaxLength(100);
        builder.Property(d => d.Kind).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(d => new { d.PropertyId, d.Name }).IsUnique();
    }
}
