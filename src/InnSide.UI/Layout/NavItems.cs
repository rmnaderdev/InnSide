using InnSide.UI.Services;
using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace InnSide.UI.Layout;

public sealed record NavItem(NavSection Section, string Label, string Href, string Icon, NavLinkMatch Match = NavLinkMatch.Prefix);

/// <summary>The five navigation items, in the order docs/DESIGN.md "App shell" gives them.</summary>
public static class NavItems
{
    public static readonly IReadOnlyList<NavItem> All =
    [
        new(NavSection.Home, "Home", "", Icons.Material.Outlined.Home, NavLinkMatch.All),
        new(NavSection.Requests, "Requests", "requests", Icons.Material.Outlined.Assignment),
        new(NavSection.Rooms, "Rooms", "rooms", Icons.Material.Outlined.Bed),
        new(NavSection.ShiftLog, "Shift log", "shift-log", Icons.Material.Outlined.ImportContacts),
        new(NavSection.Messages, "Messages", "messages", Icons.Material.Outlined.ChatBubbleOutline),
    ];

    /// <summary>Badge text: the count, capped so it fits the badge.</summary>
    public static string BadgeText(int count) => count > 99 ? "99+" : count.ToString();
}
