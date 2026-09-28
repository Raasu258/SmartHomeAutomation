using MudBlazor;

namespace SmartHomeAutomation.UI.Components;

internal static class Dialogs
{
    // Auf dem Handy nimmt ein Dialog ohnehin fast den ganzen Bildschirm ein, FullWidth macht ihn dort gut bedienbar.
    public static readonly DialogOptions Options = new()
    {
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
        CloseOnEscapeKey = true,
    };
}
