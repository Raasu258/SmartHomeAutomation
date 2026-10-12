using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace SmartHomeAutomation.UI.Layout;

// RequiresStorage: nur sichtbar, wenn das Lager in den Einstellungen eingeschaltet ist.
internal sealed record NavItem(
    string Href, string Title, string Icon, NavLinkMatch Match = NavLinkMatch.Prefix, bool RequiresStorage = false);

internal static class NavItems
{
    // Eine Liste für beide Navigationen: Leiste unten (Handy) und oben (breite Bildschirme).
    public static readonly IReadOnlyList<NavItem> All =
    [
        new("", "Start", Icons.Material.Filled.Home, NavLinkMatch.All),
        new("products", "Produkte", Icons.Material.Filled.Inventory2),
        new("recipes", "Rezepte", Icons.Material.Filled.MenuBook),
        new("jobs", "Jobs", Icons.Material.Filled.Event),
        new("storage", "Lager", Icons.Material.Filled.Warehouse, RequiresStorage: true),
    ];
}
