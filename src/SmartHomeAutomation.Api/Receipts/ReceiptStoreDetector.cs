using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.Api.Receipts;

// Deutsche Supermärkte drucken ihren Namen oben auf den Bon ("REWE Sophie Walther oHG", "EDEKA Center Müller").
// Treffer = ein angelegter Ladenname steht als ganzes Wort in den ersten Kopfzeilen, Groß/klein egal.
// Bei mehreren gewinnt der längste Name: "REWE City" schlägt "REWE".
// Läden, die nur ein Logo drucken (Lidl), erkennt das nicht. Dann wählt der Nutzer im Dialog selbst.
internal static class ReceiptStoreDetector
{
    // Weiter unten steht Adresse, Steuernummer usw. und irgendwann Werbung, die andere Läden erwähnen könnte.
    private const int MaxHeaderLines = 6;

    public static Guid? Detect(IReadOnlyList<string> header, IReadOnlyList<StoreDto> stores)
    {
        var lines = header.Take(MaxHeaderLines).ToList();
        return stores
            .Where(store => lines.Any(line => ContainsWord(line, store.Name)))
            .OrderByDescending(store => store.Name.Length)
            .Select(store => (Guid?)store.Id)
            .FirstOrDefault();
    }

    // Ganzes Wort, damit ein Laden "Rewe" nicht in "Prewetzki Bäckerei" gefunden wird.
    private static bool ContainsWord(string line, string word) =>
        Regex.IsMatch(line, $@"(?<!\w){Regex.Escape(word)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
