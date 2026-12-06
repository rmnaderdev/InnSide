using System.Security.Claims;
using InnSide.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace InnSide.Web.Features.Auth;

/// <summary>
/// Puts the user's organization, property, department and manager flag in the sign-in cookie,
/// so the tenant filter and permission checks don't need a database lookup per request.
/// </summary>
internal sealed class AppUserClaimsPrincipalFactory(UserManager<AppUser> userManager, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser>(userManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim(InnSideClaimTypes.OrganizationId, user.OrganizationId.ToString()));
        identity.AddClaim(new Claim(InnSideClaimTypes.PropertyId, user.PropertyId.ToString()));
        identity.AddClaim(new Claim(InnSideClaimTypes.DepartmentId, user.DepartmentId.ToString()));
        if (user.IsManager)
        {
            identity.AddClaim(new Claim(InnSideClaimTypes.Manager, "true"));
        }

        return identity;
    }
}
