using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Data;

/// <summary>
/// The application's EF Core context. Identity's user tables live here too.
/// InnSide has no roles (permissions are a department plus a manager flag),
/// so it derives from <see cref="IdentityUserContext{TUser, TKey}"/>.
/// </summary>
public sealed class InnSideDbContext(DbContextOptions<InnSideDbContext> options)
    : IdentityUserContext<AppUser, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Each feature keeps its EF configuration next to its endpoints (Features/<Feature>/).
        builder.ApplyConfigurationsFromAssembly(typeof(InnSideDbContext).Assembly);
    }
}
