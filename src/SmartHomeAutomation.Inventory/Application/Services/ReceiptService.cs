using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

// Verbindet Kassenzettel-Texte mit Produkten. Gelernt wird beim Buchen:
//   ProductReceiptAlias: "TOFFIFEE 15ER" ist bei Rewe diese Variante
//   ProductVariant.PackageSize: eine Packung davon sind 125 g
internal sealed class ReceiptService(InventoryDbContext db) : IReceiptService
{
    public async Task<IReadOnlyList<ReceiptMatchDto?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        // Lädt alle Namen auf einmal. Bei einem Haushaltskatalog sind das ein paar hundert.
        var variants = await (
                from v in db.ProductVariants.AsNoTracking()
                join p in db.Products.AsNoTracking() on v.ProductId equals p.Id
                where !p.IsArchived
                select new { v.Id, v.Name, Match = new ReceiptMatchDto(p.Id, v.PackageSize) })
            .ToListAsync(ct);
        var products = await db.Products.AsNoTracking()
            .Where(p => !p.IsArchived)
            .ToListAsync(ct);
        var aliases = await db.ProductReceiptAliases.AsNoTracking()
            .Where(a => a.StoreId == storeId)
            .ToDictionaryAsync(a => a.Text, a => a.VariantId, ct);

        var variantById = variants.ToDictionary(v => v.Id, v => v.Match);
        var variantByName = UniqueByKey(variants.Select(v => (v.Name, v.Match)));
        var productByName = UniqueByKey(products.SelectMany(p => p.AllNames().Select(name => (name, new ReceiptMatchDto(p.Id, null)))));

        return texts.Select(Match).ToList();

        // Vom sichersten zum unsichersten Hinweis.
        ReceiptMatchDto? Match(string text)
        {
            // 1. In diesem Laden schon einmal so gebucht.
            if (aliases.TryGetValue(ProductReceiptAlias.Normalize(text), out var variantId)
                && variantById.TryGetValue(variantId, out var learned))
                return learned;
            // 2. In einem anderen Laden gelernt: Die Variante heißt wie der Bon-Text.
            if (variantByName.TryGetValue(TextKey.Of(text), out var variant))
                return variant;
            // 3. Der Bon druckt den Produktnamen, mit oder ohne Größe: "WEIZENMEHL 1KG" → "Weizenmehl".
            return productByName.GetValueOrDefault(TextKey.Of(text))
                ?? productByName.GetValueOrDefault(TextKey.Of(ReceiptAmount.SuggestName(text)));
        }
    }

    public async Task<int> BookAsync(BookReceiptRequest request, CancellationToken ct = default)
    {
        await EnsureReferencesExistAsync(request, ct);

        // Auch archivierte Produkte: Ihr Name ist noch vergeben. Wer so etwas wieder kauft, will es zurück.
        var products = await db.Products.ToListAsync(ct);
        var variants = await db.ProductVariants.ToListAsync(ct);
        var aliases = await db.ProductReceiptAliases.Where(a => a.StoreId == request.StoreId).ToDictionaryAsync(a => a.Text, ct);

        foreach (var line in request.Lines)
        {
            var product = FindOrCreateProduct(line, products);
            var amount = StockService.ToDefaultUnit(line.Amount, line.Unit, product.DefaultUnit);
            db.StockEntries.Add(new StockEntry(product.Id, line.StorageLocationId, amount, line.BestBefore));
            db.StockMovements.Add(StockMovement.Added(product, amount));

            Learn(line, product, amount, request.StoreId, variants, aliases);
        }

        // Ein einziges SaveChanges = eine Transaktion. Scheitert vorher eine Zeile, ist noch nichts gespeichert.
        await db.SaveChangesAsync(ct);
        return request.Lines.Count;
    }

    private Product FindOrCreateProduct(BookReceiptLine line, List<Product> products)
    {
        if ((line.ProductId is null) == (line.NewProduct is null))
            throw new ArgumentException(T($"'{line.Text}': Entweder ein bestehendes oder ein neues Produkt angeben."));

        if (line.ProductId is { } id)
        {
            var existing = products.FirstOrDefault(p => p.Id == id)
                ?? throw new ArgumentException(T($"'{line.Text}': Produkt {id} existiert nicht."));
            return !existing.IsArchived
                ? existing
                : throw new ArgumentException(T($"'{existing.DisplayName}' ist archiviert und kann nicht eingelagert werden."));
        }

        var wanted = line.NewProduct!;
        var key = TextKey.Of(wanted.Name);
        if (key.Length > 0 && FindByName(key, products) is { } sameName)
        {
            if (sameName.IsArchived)
                sameName.Restore();
            return sameName;
        }

        // Der Bon verrät weder Lebensmittelgruppe noch Ernährungsform. "Sonstiges" und "mit Fleisch" sind die
        // vorsichtigen Werte: So wird ein Rezept nie fälschlich als vegan angezeigt.
        Product product = wanted.IsFood
            ? new FoodProduct(wanted.Name, wanted.Unit, ProductOrigin.UserCreated, FoodCategory.Other, DietType.Omnivore)
            : new Product(wanted.Name, wanted.Unit, ProductOrigin.UserCreated);
        product.ChangeDefaultStorageLocation(line.StorageLocationId);

        db.Products.Add(product);
        products.Add(product);   // steht der Name zweimal auf dem Bon, wird er nur einmal angelegt
        return product;
    }

    // Übersetzte Namen dürfen doppelt vorkommen. Dann lieber ein neues Produkt als das falsche.
    private static Product? FindByName(string key, List<Product> products)
    {
        if (products.FirstOrDefault(p => TextKey.Of(p.Name) == key) is { } original)
            return original;

        var translated = products.Where(p => p.AllNames().Any(name => TextKey.Of(name) == key)).Take(2).ToList();
        return translated.Count == 1 ? translated[0] : null;
    }

    // Merkt sich für den nächsten Bon, was der Text bedeutet und wie viel in einer Packung ist.
    private void Learn(BookReceiptLine line, Product product, decimal amount, Guid? storeId,
        List<ProductVariant> variants, Dictionary<string, ProductReceiptAlias> aliases)
    {
        // Sehr lange oder leere Texte sind Lesefehler. Einlagern ja, merken nein.
        var text = ProductReceiptAlias.Normalize(line.Text);
        if (text.Length is 0 or > ProductReceiptAlias.MaxTextLength)
            return;

        var alias = aliases.GetValueOrDefault(text);
        // Die gelernte Variante gilt nur weiter, wenn der Nutzer nicht auf ein anderes Produkt gewechselt hat.
        var variant = variants.FirstOrDefault(v => v.Id == alias?.VariantId && v.ProductId == product.Id)
            ?? variants.FirstOrDefault(v => v.ProductId == product.Id && TextKey.Of(v.Name) == TextKey.Of(text));
        if (variant is null)
        {
            variant = new ProductVariant(product.Id, text, null, null);
            db.ProductVariants.Add(variant);
            variants.Add(variant);
        }

        if (variant.PackageSize is null && line.Pieces is > 0 and var pieces && product.DefaultUnit != MeasuringUnit.Piece
            && decimal.Round(amount / pieces, Quantity.Scale) is > 0 and var size)
            variant.ChangeDetails(size, variant.Brand);

        if (alias is not null)
            alias.ChangeVariant(variant.Id);
        else if (storeId is { } store)
            aliases[text] = db.ProductReceiptAliases.Add(new ProductReceiptAlias(store, text, variant.Id)).Entity;
    }

    // Unbekannte Ids im Body sind ungültige Eingaben (400).
    private async Task EnsureReferencesExistAsync(BookReceiptRequest request, CancellationToken ct)
    {
        if (request.Lines.Count == 0)
            throw new ArgumentException(T("Der Kassenzettel hat keine Zeilen."));
        if (request.StoreId is { } storeId && !await db.Stores.AnyAsync(s => s.Id == storeId, ct))
            throw new ArgumentException(T($"Laden {storeId} existiert nicht."));

        var locationIds = request.Lines.Select(l => l.StorageLocationId).Distinct().ToList();
        if (await db.StorageLocations.CountAsync(l => locationIds.Contains(l.Id), ct) != locationIds.Count)
            throw new ArgumentException(T("Mindestens ein Lagerort existiert nicht."));
    }

    // Mehrdeutige Namen fallen raus: Lieber kein Vorschlag als ein falscher.
    // Distinct: Heißt "Couscous" in zwei Sprachen gleich, ist das trotzdem nur ein Produkt.
    private static Dictionary<string, ReceiptMatchDto> UniqueByKey(IEnumerable<(string Name, ReceiptMatchDto Match)> entries) =>
        entries
            .GroupBy(e => TextKey.Of(e.Name), e => e.Match)
            .Where(g => g.Key.Length > 0 && g.Distinct().Count() == 1)
            .ToDictionary(g => g.Key, g => g.First());
}
