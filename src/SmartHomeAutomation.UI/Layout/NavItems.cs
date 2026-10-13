using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace SmartHomeAutomation.UI.Layout;

// RequiresStorage: nur sichtbar, wenn das Lager in den Einstellungen eingeschaltet ist.
internal sealed record NavItem(
    string Href, string Title, string Icon, NavLinkMatch Match = NavLinkMatch.Prefix, bool RequiresStorage = false);

internal static class NavItems
{
    // Eine Liste für beide Navigationen: Leiste unten (Handy) und oben (breite Bildschirme).
    // Höchstens fünf Einträge, sonst wird die Leiste auf dem Handy zu eng. Deshalb sind Lagerorte/Läden (/storage)
    // und Kategorien (/products/categories) Unterseiten mit eigenem Button statt eigener Menüpunkt.
    public static readonly IReadOnlyList<NavItem> All =
    [
        new("", "Start", Icons.Material.Filled.Home, NavLinkMatch.All),
        new("stock", "Bestand", Icons.Material.Filled.Kitchen, RequiresStorage: true),
        new("products", "Katalog", Icons.Material.Filled.Inventory2),
        new("recipes", "Rezepte", Icons.Material.Filled.MenuBook),
        new("jobs", "Jobs", Icons.Material.Filled.Event),
    ];
}
