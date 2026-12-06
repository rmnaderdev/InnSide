namespace InnSide.Contracts.Realtime;

/// <summary>
/// Events the server pushes to clients over the SignalR hub at <see cref="ApiRoutes.Hub"/>.
/// Each connection joins a group for its property, its department and its user.
/// Each feature phase adds its events here; the server sends them only after SaveChanges succeeds.
/// </summary>
public interface IInnSideClient
{
}
