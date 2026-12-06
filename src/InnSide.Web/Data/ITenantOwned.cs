namespace InnSide.Web.Data;

/// <summary>
/// A row that belongs to one property. <see cref="InnSideDbContext"/> gives every
/// implementing entity foreign keys to its organization and property, and a global
/// query filter that limits reads to the signed-in user's property.
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; set; }

    Guid PropertyId { get; set; }
}
