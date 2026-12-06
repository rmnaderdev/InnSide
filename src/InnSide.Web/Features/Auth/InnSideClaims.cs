using System.Security.Claims;

namespace InnSide.Web.Features.Auth;

/// <summary>Claims InnSide adds to the sign-in cookie, on top of Identity's user id and name.</summary>
public static class InnSideClaimTypes
{
    public const string OrganizationId = "innside:organization";
    public const string PropertyId = "innside:property";
    public const string DepartmentId = "innside:department";
    public const string Manager = "innside:manager";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        GetGuid(user, ClaimTypes.NameIdentifier) ?? throw MissingClaim(ClaimTypes.NameIdentifier);

    public static Guid GetPropertyId(this ClaimsPrincipal user) =>
        user.FindPropertyId() ?? throw MissingClaim(InnSideClaimTypes.PropertyId);

    public static Guid GetDepartmentId(this ClaimsPrincipal user) =>
        GetGuid(user, InnSideClaimTypes.DepartmentId) ?? throw MissingClaim(InnSideClaimTypes.DepartmentId);

    public static bool IsManager(this ClaimsPrincipal user) => user.HasClaim(InnSideClaimTypes.Manager, "true");

    /// <summary>The signed-in user's property, or null for an anonymous user.</summary>
    public static Guid? FindPropertyId(this ClaimsPrincipal user) => GetGuid(user, InnSideClaimTypes.PropertyId);

    private static Guid? GetGuid(ClaimsPrincipal user, string claimType) =>
        Guid.TryParse(user.FindFirstValue(claimType), out var value) ? value : null;

    private static InvalidOperationException MissingClaim(string claimType) =>
        new($"The signed-in user has no '{claimType}' claim.");
}
