namespace SmartHomeAutomation.UI.Settings;

public static class ServerAddress
{
    // HttpClient hängt relative Pfade nur korrekt an, wenn die Basis-Adresse mit "/" endet.
    public static Uri Normalize(Uri address) =>
        address.AbsoluteUri.EndsWith('/') ? address : new Uri(address.AbsoluteUri + "/");

    public static bool TryParse(string? text, out Uri address)
    {
        address = null!;
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return false;

        address = Normalize(uri);
        return true;
    }
}
