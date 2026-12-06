using InnSide.Contracts.Rooms;
using InnSide.Web.Features.Properties;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Rooms;

internal static class RoomMapping
{
    /// <summary>Loads what <see cref="ToDto"/> reads: the author with their department, and the request's number.</summary>
    public static IQueryable<RoomUpdate> WithDtoData(this IQueryable<RoomUpdate> updates) =>
        updates
            .Include(u => u.Author).ThenInclude(a => a.Department)
            .Include(u => u.Request);

    public static RoomUpdateDto ToDto(this RoomUpdate update) => new(
        update.Id,
        update.LocationId,
        update.Status,
        update.Note,
        update.Author.ToSummaryDto(),
        update.CreatedAt,
        update.Request?.Number);
}
