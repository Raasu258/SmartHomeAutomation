using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartHomeAutomation.SharedKernel;

// Liest JSON, das als EmbeddedResource in einer Modul-DLL steckt (Seed-Daten).
// Fehler in der Datei sind Programmierfehler, kein Nutzerfehler: Sie werden bewusst nicht als ArgumentException
// geworfen, sondern als JsonException/InvalidOperationException und landen damit als 500.
public static class EmbeddedJson
{
    // Gleiche Regeln wie die API: camelCase, Enums als Text ("Gram"), keine Zahlen für Enums.
    // RespectNullableAnnotations/RespectRequiredConstructorParameters: fehlt "name" in der Datei,
    // gibt es sofort eine klare JsonException statt eines stillen null im Record.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    // resourceName ist "<RootNamespace>.<Ordner>.<Datei>", z. B. "SmartHomeAutomation.Inventory.Data.Seed.products.json".
    public static async Task<T> ReadAsync<T>(Assembly assembly, string resourceName, CancellationToken ct = default)
    {
        await using var stream = assembly.GetManifestResourceStream(resourceName)
                                 ?? throw new InvalidOperationException(
                                     $"Resource '{resourceName}' fehlt in {assembly.GetName().Name}. Ist die Datei als EmbeddedResource eingetragen?");

        return await JsonSerializer.DeserializeAsync<T>(stream, Options, ct)
               ?? throw new InvalidOperationException($"Resource '{resourceName}' ist leer.");
    }
}
