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
        new("", T("Start"), Icons.Material.Filled.Home, NavLinkMatch.All),
        new("stock", T("Bestand"), Icons.Material.Filled.Kitchen, RequiresStorage: true),
        new("products", T("Katalog"), Icons.Material.Filled.Inventory2),
        new("recipes", T("Rezepte"), Icons.Material.Filled.MenuBook),
        new("jobs", T("Jobs"), Icons.Material.Filled.Event),
    ];
}
