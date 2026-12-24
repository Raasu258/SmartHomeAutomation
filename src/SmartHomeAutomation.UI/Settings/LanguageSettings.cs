using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;

namespace SmartHomeAutomation.UI.Settings;

// Merkt sich die Sprache auf diesem Gerät. Gelesen wird sie von wwwroot/lang/language.js, bevor die App startet:
// Die Texte sind dann schon überall richtig, deshalb wird die Seite nach dem Umschalten neu geladen.
public sealed class LanguageSettings(IJSRuntime js, NavigationManager navigation, ISnackbar snackbar)
{
    public async Task ChangeAsync(string code)
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", "language", code);
        }
        catch (JSException)   // z. B. wenn der Browser das Speichern für diese Seite verbietet
        {
            snackbar.Add(T("Der Browser lässt das Speichern der Sprache nicht zu."), Severity.Error);
            return;
        }
        navigation.NavigateTo(navigation.Uri, forceLoad: true);
    }
}
