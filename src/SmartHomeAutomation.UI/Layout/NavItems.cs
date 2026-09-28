using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace SmartHomeAutomation.UI.Layout;

internal sealed record NavItem(string Href, string Title, string Icon, NavLinkMatch Match = NavLinkMatch.Prefix);

internal static class NavItems
{
    // Eine Liste für beide Navigationen: Leiste unten (Handy) und oben (breite Bildschirme).
    public static readonly IReadOnlyList<NavItem> All =
    [
        new("", "Start", Icons.Material.Filled.Home, NavLinkMatch.All),
        new("products", "Produkte", Icons.Material.Filled.Inventory2),
        new("recipes", "Rezepte", Icons.Material.Filled.MenuBook),
        new("jobs", "Jobs", Icons.Material.Filled.Event),
    ];
}
