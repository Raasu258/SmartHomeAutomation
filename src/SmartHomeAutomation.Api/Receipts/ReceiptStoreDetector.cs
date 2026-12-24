using SmartHomeAutomation.Inventory.Contracts.Stores;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Api.Receipts;

// Id gesetzt: Der Laden ist schon angelegt. Id null: Eine bekannte Kette steht auf dem Bon, aber der Laden fehlt noch.
// Das UI bietet dann an, ihn anzulegen.
internal sealed record DetectedStore(Guid? Id, string Name);

// Welcher Laden hat den Bon gedruckt? Sucht zuerst die angelegten Läden, dann die bekannten Ketten.
internal static class ReceiptStoreDetector
{
    // Oben steht der Laden, weiter unten können auch Artikel oder Werbung andere Namen enthalten.
    private const int HeaderRows = 6;

    private static readonly string[] KnownChains =
        ["Rewe", "Edeka", "Aldi", "Lidl", "Kaufland", "Penny", "Netto", "Norma", "Globus", "dm", "Rossmann"];

    public static DetectedStore? Detect(IReadOnlyList<string> rows, IReadOnlyList<StoreDto> stores)
    {
        // Lidl druckt oben nur ein Logo, der Name steht erst im Kleingedruckten. Deshalb danach im ganzen Bon suchen.
        foreach (var area in new[] { rows.Take(HeaderRows).ToList(), rows })
        {
            // Längster Name zuerst: "Rewe City" schlägt "Rewe".
            if (stores.OrderByDescending(s => s.Name.Length).FirstOrDefault(s => Mentions(area, s.Name)) is { } store)
                return new DetectedStore(store.Id, store.Name);
            if (KnownChains.FirstOrDefault(chain => Mentions(area, chain)) is { } chain)
                return new DetectedStore(null, chain);
        }
        return null;
    }

    // Vergleicht ganze Wörter über TextKey, damit "ALDI SUED" zu "Aldi Süd" passt, aber "Rewe" nicht zu "Prewetzki".
    // Mehrere Wörter hintereinander zählen auch zusammen: Rewe druckt sein Logo gern als "R E W E".
    private static bool Mentions(IReadOnlyList<string> rows, string name)
    {
        var wanted = TextKey.Of(name);
        return wanted.Length > 0 && rows.Any(row =>
        {
            var words = row.Split([' ', '.', '-', '/', ',', ':'], StringSplitOptions.RemoveEmptyEntries).Select(TextKey.Of).ToList();
            return Enumerable.Range(0, words.Count).Any(start => StartsWithWords(words, start, wanted));
        });
    }

    private static bool StartsWithWords(List<string> words, int start, string wanted)
    {
        var joined = "";
        for (var i = start; i < words.Count && joined.Length < wanted.Length; i++)
            joined += words[i];
        return joined == wanted;
    }
}
