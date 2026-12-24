using System.Security.Cryptography;
using System.Text;

namespace SmartHomeAutomation.Api.Auth;

// Abschnitt "Auth" der Konfiguration. Im Container über .env (siehe .env.example).
internal sealed class AuthSettings
{
    // Ein Passwort für den ganzen Haushalt. Leer = kein Login, jeder im Netzwerk darf alles.
    public string? Password { get; init; }

    // Für Programme, die sich nicht über ein Formular anmelden können (Home Assistant, Skripte). Header "X-Api-Key".
    public string? ApiKey { get; init; }

    public bool IsEnabled => !string.IsNullOrWhiteSpace(Password);

    // Steht im Login-Cookie. Ändert man das Passwort, passt sie nicht mehr, und alle Geräte müssen sich neu anmelden.
    public string PasswordFingerprint => Convert.ToHexString(Hash(Password ?? ""));

    public bool IsPassword(string? candidate) => IsEnabled && AreEqual(candidate, Password);
    public bool IsApiKey(string? candidate) => !string.IsNullOrWhiteSpace(ApiKey) && AreEqual(candidate, ApiKey);

    // "==" hört beim ersten falschen Zeichen auf. Aus der Antwortzeit ließe sich das Passwort Zeichen für Zeichen erraten.
    // FixedTimeEquals braucht immer gleich lang, durch den Hash auch bei verschieden langen Eingaben.
    private static bool AreEqual(string? candidate, string? secret) =>
        CryptographicOperations.FixedTimeEquals(Hash(candidate ?? ""), Hash(secret ?? ""));

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
