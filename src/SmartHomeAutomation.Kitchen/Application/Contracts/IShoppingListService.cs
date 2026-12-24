using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Eine gemeinsame Einkaufsliste für den Haushalt.
public interface IShoppingListService
{
    // Rechnet vorher aus, was gerade fehlt, und gleicht die berechneten Zeilen ab. Die Liste ist also immer aktuell,
    // niemand muss sie anstoßen. Offene Zeilen zuerst.
    Task<IReadOnlyList<ShoppingItemDto>> GetAsync(CancellationToken ct = default);

    Task<ShoppingItemDto> AddAsync(AddShoppingItemRequest request, CancellationToken ct = default);

    // Abhaken oder wieder öffnen. null = Zeile unbekannt.
    // Abgehakte berechnete Zeilen verschwinden von selbst, sobald die Ware eingelagert ist.
    Task<ShoppingItemDto?> UpdateAsync(Guid id, UpdateShoppingItemRequest request, CancellationToken ct = default);

    // false = Zeile unbekannt. Berechnete Zeilen: ConflictException, sie stünden beim nächsten Abruf wieder da.
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
