using InnSide.Contracts.Rooms;
using InnSide.Web.Features.Properties;

namespace InnSide.Web.Features.Rooms;

internal static class RoomMapping
{
    /// <summary>Needs <see cref="RoomUpdate.Author"/> and the author's department loaded.</summary>
    public static RoomUpdateDto ToDto(this RoomUpdate update) =>
        new(update.Id, update.Status, update.Note, update.Author.ToSummaryDto(), update.CreatedAt);
}
