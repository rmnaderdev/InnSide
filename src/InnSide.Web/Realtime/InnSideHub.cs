using InnSide.Contracts.Realtime;
using InnSide.Web.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace InnSide.Web.Realtime;

/// <summary>
/// The one SignalR hub. Clients only listen: they change data through the API, and the
/// endpoints push events through <c>IHubContext&lt;InnSideHub, IInnSideClient&gt;</c> after SaveChanges.
/// </summary>
[Authorize]
public sealed class InnSideHub : Hub<IInnSideClient>
{
    public override async Task OnConnectedAsync()
    {
        var user = Context.User!;

        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Property(user.GetPropertyId()));
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Department(user.GetDepartmentId()));
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.User(user.GetUserId()));

        await base.OnConnectedAsync();
    }
}

/// <summary>Group names on <see cref="InnSideHub"/>. SignalR removes a connection from its groups when it disconnects.</summary>
public static class HubGroups
{
    public static string Property(Guid propertyId) => $"property:{propertyId}";

    public static string Department(Guid departmentId) => $"department:{departmentId}";

    public static string User(Guid userId) => $"user:{userId}";
}
