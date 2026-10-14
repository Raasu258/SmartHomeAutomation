using SmartHomeAutomation.UI.Settings;

namespace SmartHomeAutomation.UI.Api;

// Bilder lädt der Browser bzw. die WebView selbst über <img src>, nicht der HttpClient.
// Deshalb absolute URLs: In der App (MAUI) liegt die Seite nicht auf dem Server, ein relativer Pfad liefe ins Leere.
public sealed class ImageUrls(IServerSettings server)
{
    public string? Product(Guid? imageId, bool full = false) => Build("api/inventory/images", imageId, full);

    public string? Recipe(Guid? imageId, bool full = false) => Build("api/kitchen/images", imageId, full);

    private string? Build(string path, Guid? imageId, bool full) => imageId is { } id
        ? new Uri(server.BaseAddress, full ? $"{path}/{id}?size=full" : $"{path}/{id}").AbsoluteUri
        : null;
}
