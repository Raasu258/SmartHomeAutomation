using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

// usageChecks: Antworten anderer Module auf "Verwendest du das Produkt noch?". Leer, wenn kein Modul fragt.
internal sealed class ProductCatalog(InventoryDbContext db, IEnumerable<IProductUsageCheck> usageChecks) : IProductCatalog
{
    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        Product product = request.Food is { } food
            ? new FoodProduct(request.Name, request.DefaultUnit, ProductOrigin.UserCreated, food.Category, food.Diet, food.Allergens, food.Dosing)
            : new Product(request.Name, request.DefaultUnit, ProductOrigin.UserCreated);
        product.ReplaceTranslations(request.Translations);
        product.ChangeStockRules(request.MinimumStock, request.IsAlwaysAvailable);

        await SetDefaultStorageLocationAsync(product, request.DefaultStorageLocationId, ct);
        await SetCategoryAsync(product, request.CategoryId, ct);
        await EnsureUniqueNameAsync(product.Id, product.Name, ct);

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return product.ToDto();
    }

    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return product?.ToDto();
    }

    public async Task<IReadOnlyDictionary<Guid, ProductDto>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return new Dictionary<Guid, ProductDto>();

        var products = await db.Products.AsNoTracking().Where(p => idList.Contains(p.Id)).ToListAsync(ct);
        return products.ToDictionary(p => p.Id, p => p.ToDto());
    }

    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(
        bool foodOnly = false, bool includeArchived = false, Guid? categoryId = null, ProductOrigin? origin = null, CancellationToken ct = default)
    {
        IQueryable<Product> query = foodOnly ? db.Products.OfType<FoodProduct>() : db.Products;
        if (!includeArchived)
            query = query.Where(p => !p.IsArchived);
        if (categoryId is { } id)
            query = query.Where(p => p.CategoryId == id);
        if (origin is { } wanted)
            query = query.Where(p => p.Origin == wanted);

        var products = await query.AsNoTracking().ToListAsync(ct);
        // Hier sortieren statt in der Datenbank: Nach welchem Namen, hängt von der Sprache des Nutzers ab.
        return products.Select(p => p.ToDto()).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<ProductDto?> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default)
    {
        // Eine neue Einheit rechnet den Bestand um. Dabei darf niemand dazwischen verbrauchen oder reservieren.
        await using var transaction = await db.LockStockAsync(ct);

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return null;

        var oldUnit = product.DefaultUnit;
        product.Rename(request.Name);
        product.ReplaceTranslations(request.Translations);
        product.ChangeDefaultUnit(request.DefaultUnit);
        product.ChangeStockRules(request.MinimumStock, request.IsAlwaysAvailable);
        await SetDefaultStorageLocationAsync(product, request.DefaultStorageLocationId, ct);
        await SetCategoryAsync(product, request.CategoryId, ct);

        switch (product, request.Food)
        {
            case (FoodProduct food, { } details):
                food.ChangeFoodDetails(details.Category, details.Diet, details.Allergens ?? [], details.Dosing);
                break;
            case (FoodProduct, null):
                throw new ArgumentException(T("Das Produkt ist ein Lebensmittel, 'food' muss angegeben werden."));
            case (_, not null):
                throw new ArgumentException(T("Das Produkt ist kein Lebensmittel, 'food' ist nicht erlaubt."));
        }

        await EnsureUniqueNameAsync(product.Id, product.Name, ct);
        await ConvertStockAsync(product.Id, oldUnit, product.DefaultUnit, ct);
        await ConvertVariantPackageSizesAsync(product.Id, oldUnit, product.DefaultUnit, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return product.ToDto();
    }

    public Task<bool> ArchiveAsync(Guid id, CancellationToken ct = default) =>
        SetArchivedAsync(id, archived: true, ct);

    public Task<bool> RestoreAsync(Guid id, CancellationToken ct = default) =>
        SetArchivedAsync(id, archived: false, ct);

    private async Task<bool> SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return false;

        if (archived) product.Archive();
        else product.Restore();

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<ProductDeletionResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return ProductDeletionResult.NotFound;

        // Der nächste Seed-Lauf würde ein gelöschtes Seed-Produkt ohnehin neu anlegen. Ausblenden reicht.
        if (product.Origin == ProductOrigin.Seed)
            throw new ConflictException(T($"'{product.DisplayName}' gehört zum Grundbestand und kann nur archiviert werden."));

        if (await IsFreeAsync(product.Id, ct))
        {
            await HardDeleteAsync([product], ct);
            return ProductDeletionResult.Deleted;
        }

        product.RequestDeletion();
        await db.SaveChangesAsync(ct);
        return ProductDeletionResult.DeletionRequested;
    }

    public async Task<int> PurgePendingDeletionsAsync(CancellationToken ct = default)
    {
        var pending = await db.Products.Where(p => p.DeletionRequestedAt != null).ToListAsync(ct);

        var free = new List<Product>();
        foreach (var product in pending)
            if (await IsFreeAsync(product.Id, ct))
                free.Add(product);

        await HardDeleteAsync(free, ct);
        return free.Count;
    }

    // Frei = kein Bestand und von keinem anderen Modul mehr verwendet.
    private async Task<bool> IsFreeAsync(Guid productId, CancellationToken ct)
    {
        if (await db.StockEntries.AnyAsync(e => e.ProductId == productId, ct))
            return false;

        foreach (var check in usageChecks)
            if (await check.IsInUseAsync(productId, ct))
                return false;

        return true;
    }

    // Varianten (samt Barcodes und Bon-Texten) und Zusatzfeld-Werte löscht Postgres per ON DELETE CASCADE.
    // Das Bild nicht: Der FK zeigt vom Produkt aufs Bild, nicht umgekehrt. Deshalb selbst löschen,
    // in derselben Transaktion (wie beim Rezept).
    private async Task HardDeleteAsync(IReadOnlyList<Product> products, CancellationToken ct)
    {
        if (products.Count == 0)
            return;

        var imageIds = products.Select(p => p.ImageId).OfType<Guid>().ToList();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Products.RemoveRange(products);
        await db.SaveChangesAsync(ct);
        if (imageIds.Count > 0)
            await db.Images.Where(i => imageIds.Contains(i.Id)).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // Der Unique-Index in der DB ist die letzte Absicherung. Diese Prüfung liefert vorher eine verständliche Meldung.
    // Groß-/Kleinschreibung egal: Die Spalte hat eine case-insensitive Collation, "==" wird in SQL damit verglichen.
    private async Task EnsureUniqueNameAsync(Guid id, string name, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Id != id && p.Name == name, ct))
            throw new ConflictException(T($"Ein Produkt mit dem Namen '{name}' existiert bereits."));
    }

    // Existiert der Lagerort? Betrifft ein anderes Objekt, deshalb hier und nicht in der Entity.
    // Ein unbekannter Ort ist ein Eingabefehler (400), kein "nicht gefunden" (404): Das Produkt gibt es ja.
    private async Task SetDefaultStorageLocationAsync(Product product, Guid? locationId, CancellationToken ct)
    {
        if (locationId is { } id && !await db.StorageLocations.AnyAsync(l => l.Id == id, ct))
            throw new ArgumentException(T($"Lagerort {id} existiert nicht."));

        product.ChangeDefaultStorageLocation(locationId);
    }

    // Gleiches Prinzip wie beim Lagerort: Unbekannte Kategorie = Eingabefehler (400).
    private async Task SetCategoryAsync(Product product, Guid? categoryId, CancellationToken ct)
    {
        if (categoryId is { } id && !await db.ProductCategories.AnyAsync(c => c.Id == id, ct))
            throw new ArgumentException(T($"Kategorie {id} existiert nicht."));

        product.ChangeCategory(categoryId);
    }

    // Bestand ist in der DefaultUnit gespeichert und wandert mit (1500 g → 1,5 kg). Anders als Packungsgrößen darf er
    // dabei nicht verschwinden: Geht die Umrechnung nicht (g → Stück), wird die ganze Änderung abgelehnt.
    private async Task ConvertStockAsync(Guid productId, MeasuringUnit from, MeasuringUnit to, CancellationToken ct)
    {
        if (from == to)
            return;

        if (await db.StockReservations.AnyAsync(r => r.ProductId == productId, ct))
            throw new ConflictException(T("Das Produkt ist gerade für einen laufenden Job reserviert. Die Einheit lässt sich erst danach ändern."));

        var entries = await db.StockEntries.Where(e => e.ProductId == productId).ToListAsync(ct);
        if (entries.Count > 0 && !from.CanConvertTo(to))
            throw new ConflictException(T($"Das Produkt hat noch Bestand in {from}. Daraus lässt sich {to} nicht umrechnen."));

        foreach (var entry in entries)
            entry.ConvertAmount(from, to);
    }

    // Packungsgrößen der Varianten sind in der DefaultUnit angegeben und müssen bei einer Änderung mitwandern.
    private async Task ConvertVariantPackageSizesAsync(Guid productId, MeasuringUnit from, MeasuringUnit to, CancellationToken ct)
    {
        if (from == to)
            return;

        var variants = await db.ProductVariants.Where(v => v.ProductId == productId && v.PackageSize != null).ToListAsync(ct);
        foreach (var variant in variants)
            variant.ConvertPackageSize(from, to);
    }
}
