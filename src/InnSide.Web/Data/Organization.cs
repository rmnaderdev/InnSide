using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

/// <summary>A customer: a hotel company with one or more properties. The MVP has one.</summary>
public sealed class Organization
{
    public Guid Id { get; set; }

    public required string Name { get; set; }
}

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.Property(o => o.Name).HasMaxLength(200);
    }
}
