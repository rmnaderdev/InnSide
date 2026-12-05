using Microsoft.AspNetCore.Identity;

namespace InnSide.Web.Data;

/// <summary>
/// A staff member who signs in to InnSide. Phase 1 adds the organization,
/// property, department and manager flag.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
}
