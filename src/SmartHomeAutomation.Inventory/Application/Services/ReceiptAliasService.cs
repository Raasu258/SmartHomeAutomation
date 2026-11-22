using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ReceiptAliasService(InventoryDbContext db) : IReceiptAliasService
{
    public async Task<IReadOnlyList<ReceiptLineMatchDto?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        var normalized = texts.Select(ProductReceiptAlias.Normalize).ToList();

        var learned = new Dictionary<string, ReceiptLineMatchDto>();
        if (storeId is { } id)
        {
            var keys = normalized.Distinct().ToList();
            learned = await (
                    from a in db.ProductReceiptAliases.AsNoTracking()
                    join v in db.ProductVariants.AsNoTracking() on a.VariantId equals v.Id
                    join p in db.Products.AsNoTracking() on v.ProductId equals p.Id
                    where a.StoreId == id && keys.Contains(a.Text) && !p.IsArchived
                    select new { a.Text, v.ProductId, VariantId = v.Id })
                .ToDictionaryAsync(a => a.Text, a => new ReceiptLineMatchDto(a.ProductId, a.VariantId), ct);
        }

        // Fallbacks für Texte, die in diesem Laden noch nie gebucht wurden. Lädt alle Namen: Bei einem Haushaltskatalog
        // sind das ein paar hundert, gesucht wird ohnehin nur pro Bon. Mehrdeutige Schlüssel ordnen nichts zu,
        // lieber kein Vorschlag als ein falscher.
        // 1. Eine Variante heißt genau wie der Bon-Text. Das sind vor allem vom Kassenzettel angelegte Varianten,
        //    so werden sie auch in anderen Läden und ohne gewählten Laden wiedererkannt.
        var variants = await (
                from v in db.ProductVariants.AsNoTracking()
                join p in db.Products.AsNoTracking() on v.ProductId equals p.Id
                where !p.IsArchived
                select new { v.Id, v.ProductId, v.Name })
            .ToListAsync(ct);
        var byVariantName = variants
            .GroupBy(v => ProductReceiptAlias.Normalize(v.Name))
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => new ReceiptLineMatchDto(g.Single().ProductId, g.Single().Id));

        // 2. Der Bon druckt zufällig genau den Produktnamen ("TOFFIFEE" → "Toffifee"). Dann ist nur das Produkt bekannt.
        var products = await db.Products.AsNoTracking()
            .Where(p => !p.IsArchived)
            .Select(p => new { p.Id, p.Name })
            .ToListAsync(ct);
        var byProductName = products
            .GroupBy(p => NameKey(p.Name))
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => new ReceiptLineMatchDto(g.Single().Id, null));

        return normalized
            .Select(text => learned.TryGetValue(text, out var match) ? match
                : byVariantName.TryGetValue(text, out match) ? match
                : byProductName.GetValueOrDefault(NameKey(text)))
            .ToList();
    }

    public async Task RememberAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default)
    {
        if (!await db.Stores.AnyAsync(s => s.Id == request.StoreId, ct))
            throw new ArgumentException($"Laden '{request.StoreId}' existiert nicht.", nameof(request.StoreId));

        // Leere oder überlange Texte (OCR-Müll) werden nicht gelernt, statt das ganze Merken scheitern zu lassen.
        // Steht derselbe Text mehrfach im Request, gewinnt der letzte.
        var entries = request.Entries
            .Select(e => (Text: ProductReceiptAlias.Normalize(e.Text), e.VariantId))
            .Where(e => e.Text.Length is > 0 and <= ProductReceiptAlias.MaxTextLength)
            .GroupBy(e => e.Text)
            .Select(g => g.Last())
            .ToList();
        if (entries.Count == 0)
            return;

        var variantIds = entries.Select(e => e.VariantId).Distinct().ToList();
        if (await db.ProductVariants.CountAsync(v => variantIds.Contains(v.Id), ct) != variantIds.Count)
            throw new ArgumentException("Mindestens eine der Varianten existiert nicht.", nameof(request.Entries));

        var texts = entries.Select(e => e.Text).ToList();
        var existing = await db.ProductReceiptAliases
            .Where(a => a.StoreId == request.StoreId && texts.Contains(a.Text))
            .ToDictionaryAsync(a => a.Text, ct);

        foreach (var (text, variantId) in entries)
        {
            if (existing.TryGetValue(text, out var alias))
                alias.ChangeVariant(variantId);
            else
                db.ProductReceiptAliases.Add(new ProductReceiptAlias(request.StoreId, text, variantId));
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ReceiptProductResultDto>> CreateProductsAsync(CreateReceiptProductsRequest request, CancellationToken ct = default)
    {
        var locationIds = request.Entries.Select(e => e.DefaultStorageLocationId).OfType<Guid>().Distinct().ToList();
        if (await db.StorageLocations.CountAsync(l => locationIds.Contains(l.Id), ct) != locationIds.Count)
            throw new ArgumentException("Mindestens einer der Lagerorte existiert nicht.", nameof(request.Entries));

        // Auch archivierte: Der Name ist in der DB eindeutig, ein zweites "Toffifee" ginge also gar nicht.
        // Wer es wieder kauft, bekommt das alte Produkt zurück (siehe Restore unten).
        // Mehrere Produkte mit demselben Schlüssel ("Müsli", "Muesli"): das mit exakt gleichem Namen, sonst das erste.
        var byKey = (await db.Products.ToListAsync(ct))
            .GroupBy(p => NameKey(p.Name))
            .ToDictionary(g => g.Key, g => g.ToList());

        var results = new List<(Product Product, ProductVariant Variant, bool ProductCreated, bool VariantCreated)>();
        var created = new HashSet<Guid>();   // Steht ein neuer Name zweimal im Request, gilt er beide Male als angelegt.
        foreach (var entry in request.Entries)
        {
            var text = ProductReceiptAlias.Normalize(entry.Text);
            if (text.Length == 0)
                throw new ArgumentException("Bon-Text darf nicht leer sein.", nameof(request.Entries));
            var productName = entry.ProductName.Trim();

            var (product, productCreated) = FindOrCreateProduct(byKey, productName, entry);
            if (productCreated)
                created.Add(product.Id);
            var (variant, variantCreated) = await FindOrCreateVariantAsync(product, text, results, ct);
            results.Add((product, variant, created.Contains(product.Id), variantCreated));
        }

        await db.SaveChangesAsync(ct);

        var variantIds = results.Select(r => r.Variant.Id).Distinct().ToList();
        var variantDtos = await db.ProductVariants.AsNoTracking()
            .Where(v => variantIds.Contains(v.Id))
            .SelectDto(db)
            .ToDictionaryAsync(v => v.Id, ct);

        return results
            .Select(r => new ReceiptProductResultDto(r.Product.ToDto(), variantDtos[r.Variant.Id], r.ProductCreated, r.VariantCreated))
            .ToList();
    }

    private (Product Product, bool Created) FindOrCreateProduct(
        Dictionary<string, List<Product>> byKey, string name, CreateReceiptProductEntry entry)
    {
        var key = NameKey(name);
        if (key.Length > 0 && byKey.TryGetValue(key, out var candidates))
        {
            var existing = candidates.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? candidates[0];
            if (existing.IsArchived)
                existing.Restore();
            return (existing, false);
        }

        // Vom Bon kennt man weder Lebensmittelgruppe noch Ernährungsform. "Sonstiges" und "Omnivor" behaupten nichts,
        // was nicht stimmt. Der Nutzer entscheidet im Dialog pro Zeile, ob es ein Lebensmittel ist (der Typ kann
        // später nicht mehr wechseln, und nur FoodProducts dürfen Zutaten in Rezepten sein).
        Product product = entry.IsFood
            ? new FoodProduct(name, entry.Unit, ProductOrigin.UserCreated, FoodCategory.Other, DietType.Omnivore)
            : new Product(name, entry.Unit, ProductOrigin.UserCreated);
        product.ChangeDefaultStorageLocation(entry.DefaultStorageLocationId);
        db.Products.Add(product);
        byKey[key] = [product];   // Steht derselbe Name zweimal im Request, wird er nur einmal angelegt.
        return (product, true);
    }

    private async Task<(ProductVariant Variant, bool Created)> FindOrCreateVariantAsync(
        Product product, string text, IEnumerable<(Product Product, ProductVariant Variant, bool, bool)> earlier, CancellationToken ct)
    {
        var pending = earlier.Select(r => r.Variant)
            .FirstOrDefault(v => v.ProductId == product.Id && string.Equals(v.Name, text, StringComparison.OrdinalIgnoreCase));
        if (pending is not null)
            return (pending, false);

        var existing = await db.ProductVariants.FirstOrDefaultAsync(v => v.ProductId == product.Id && v.Name == text, ct);
        if (existing is not null)
            return (existing, false);

        var variant = new ProductVariant(product.Id, text, TryGetPackageSize(text, product.DefaultUnit), null);
        db.ProductVariants.Add(variant);
        return (variant, true);
    }

    // Größe aus dem Bon-Text in die Einheit des Produkts umrechnen (z. B. "2L" bei einem Produkt in Litern).
    // Passt die Dimension nicht (z. B. Volumen bei einem in Stück gezählten Produkt), bleibt es ohne Packungsgröße --
    // genau wie bisher, nur jetzt mit dem Versuch, es wenn möglich besser zu machen.
    private static decimal? TryGetPackageSize(string text, MeasuringUnit productUnit) =>
        ReceiptProductSize.TrySplit(text) is (_, { } amount, { } unit) && MeasuringUnitConversion.TryConvert(amount, unit, productUnit, out var converted)
            ? converted
            : null;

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
