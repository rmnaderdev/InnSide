using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Data;

/// <summary>
/// A staff member who signs in to InnSide. Permissions are simple: a department plus a manager flag.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid DepartmentId { get; set; }

    public Department Department { get; set; } = null!;

    /// <summary>The name shown in the app, e.g. "Maria".</summary>
    public required string DisplayName { get; set; }

    /// <summary>Optional title shown instead of the department name on the sign-in page, e.g. "General manager".</summary>
    public string? JobTitle { get; set; }

    public bool IsManager { get; set; }
}

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.DisplayName).HasMaxLength(100);
        builder.Property(u => u.JobTitle).HasMaxLength(100);
        builder.HasOne(u => u.Department).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
