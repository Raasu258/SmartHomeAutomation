using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ReceiptAliasService(InventoryDbContext db) : IReceiptAliasService
{
    public async Task<IReadOnlyList<Guid?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        var normalized = texts.Select(ProductReceiptAlias.Normalize).ToList();

        var learned = new Dictionary<string, Guid>();
        if (storeId is { } id)
        {
            var keys = normalized.Distinct().ToList();
            learned = await (
                    from a in db.ProductReceiptAliases.AsNoTracking()
                    join p in db.Products.AsNoTracking() on a.ProductId equals p.Id
                    where a.StoreId == id && keys.Contains(a.Text) && !p.IsArchived
                    select new { a.Text, a.ProductId })
                .ToDictionaryAsync(a => a.Text, a => a.ProductId, ct);
        }

        // Fallback für noch nie gebuchte Texte: Der Bon druckt zufällig genau den Produktnamen ("TOFFIFEE" → "Toffifee").
        // Lädt alle Namen. Bei einem Haushaltskatalog sind das ein paar hundert, gesucht wird ohnehin nur pro Bon.
        // Mehrdeutige Schlüssel ("Müsli" und "Muesli") ordnen nichts zu, lieber kein Vorschlag als ein falscher.
        var products = await db.Products.AsNoTracking()
            .Where(p => !p.IsArchived)
            .Select(p => new { p.Id, p.Name })
            .ToListAsync(ct);
        var byName = products
            .GroupBy(p => NameKey(p.Name))
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single().Id);

        return normalized
            .Select(text => learned.TryGetValue(text, out var productId) ? productId
                : byName.TryGetValue(NameKey(text), out productId) ? productId
                : (Guid?)null)
            .ToList();
    }

    public async Task RememberAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default)
    {
        if (!await db.Stores.AnyAsync(s => s.Id == request.StoreId, ct))
            throw new ArgumentException($"Laden '{request.StoreId}' existiert nicht.", nameof(request.StoreId));

        // Leere oder überlange Texte (OCR-Müll) werden nicht gelernt, statt das ganze Merken scheitern zu lassen.
        // Steht derselbe Text mehrfach im Request, gewinnt der letzte.
        var entries = request.Entries
            .Select(e => (Text: ProductReceiptAlias.Normalize(e.Text), e.ProductId))
            .Where(e => e.Text.Length is > 0 and <= ProductReceiptAlias.MaxTextLength)
            .GroupBy(e => e.Text)
            .Select(g => g.Last())
            .ToList();
        if (entries.Count == 0)
            return;

        var productIds = entries.Select(e => e.ProductId).Distinct().ToList();
        if (await db.Products.CountAsync(p => productIds.Contains(p.Id), ct) != productIds.Count)
            throw new ArgumentException("Mindestens eines der Produkte existiert nicht.", nameof(request.Entries));

        var texts = entries.Select(e => e.Text).ToList();
        var existing = await db.ProductReceiptAliases
            .Where(a => a.StoreId == request.StoreId && texts.Contains(a.Text))
            .ToDictionaryAsync(a => a.Text, ct);

        foreach (var (text, productId) in entries)
        {
            if (existing.TryGetValue(text, out var alias))
                alias.ChangeProduct(productId);
            else
                db.ProductReceiptAliases.Add(new ProductReceiptAlias(request.StoreId, text, productId));
        }

        await db.SaveChangesAsync(ct);
    }

    // Vergleichsschlüssel für Namen: Bons kennen keine Umlaute und kürzen Satzzeichen weg.
    // "Türk. Apfeltee" und "TUERK APFELTEE" ergeben beide "TUERKAPFELTEE".
    private static string NameKey(string text)
    {
        var key = new StringBuilder(text.Length);
        foreach (var c in text.ToUpperInvariant())
        {
            switch (c)
            {
                case 'Ä': key.Append("AE"); break;
                case 'Ö': key.Append("OE"); break;
                case 'Ü': key.Append("UE"); break;
                case 'ß': key.Append("SS"); break;   // ToUpperInvariant lässt ß stehen
                default:
                    if (char.IsLetterOrDigit(c))
                        key.Append(c);
                    break;
            }
        }
        return key.ToString();
    }
}
