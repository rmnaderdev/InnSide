using InnSide.Web.Features.Auth;

namespace InnSide.Web.Data;

/// <summary>
/// Which property the current code runs as. The global query filters read it on every query.
/// </summary>
/// <remarks>
/// Aspire's <c>AddNpgsqlDbContext</c> pools the DbContext, so the context can't take scoped
/// services in its constructor. This class is a singleton instead: it reads the property from
/// the signed-in user's claims through <see cref="IHttpContextAccessor"/>, and code that runs
/// with nobody signed in (seeding, the demo sign-in list) sets it with <see cref="BeginScope"/>.
/// </remarks>
public sealed class TenantContext(IHttpContextAccessor httpContextAccessor)
{
    private static readonly AsyncLocal<Guid?> ScopedPropertyId = new();

    /// <summary>The current property, or null when nobody is signed in and no scope is active.</summary>
    public Guid? PropertyId =>
        ScopedPropertyId.Value ?? httpContextAccessor.HttpContext?.User.FindPropertyId();

    /// <summary>Runs the code until the returned scope is disposed as <paramref name="propertyId"/>.</summary>
    public IDisposable BeginScope(Guid propertyId)
    {
        var previous = ScopedPropertyId.Value;
        ScopedPropertyId.Value = propertyId;
        return new Scope(previous);
    }

    private sealed class Scope(Guid? previous) : IDisposable
    {
        public void Dispose() => ScopedPropertyId.Value = previous;
    }
}
