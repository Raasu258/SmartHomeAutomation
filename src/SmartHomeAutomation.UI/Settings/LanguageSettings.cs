using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace SmartHomeAutomation.UI.Settings;

// Merkt sich die Sprache auf diesem Gerät. Gelesen wird sie von wwwroot/lang/language.js, bevor die App startet:
// Die Texte sind dann schon überall richtig, deshalb wird die Seite nach dem Umschalten neu geladen.
public sealed class LanguageSettings(IJSRuntime js, NavigationManager navigation)
{
    public async Task ChangeAsync(string code)
    {
        await js.InvokeVoidAsync("localStorage.setItem", "language", code);
        navigation.NavigateTo(navigation.Uri, forceLoad: true);
    }
}
