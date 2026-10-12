using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Settings;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class InventorySettingsEndpoints
{
    // Es gibt genau einen Datensatz, deshalb keine Id in der URL: GET liest ihn, PUT ersetzt ihn.
    public static IEndpointRouteBuilder MapInventorySettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/settings").WithTags("Inventory: Einstellungen");

        group.MapGet("/", Get);
        group.MapPut("/", Update);

        return app;
    }

    private static async Task<Ok<InventorySettingsDto>> Get(IInventorySettingsService settings, CancellationToken ct) =>
        TypedResults.Ok(await settings.GetAsync(ct));

    private static async Task<Ok<InventorySettingsDto>> Update(
        UpdateInventorySettingsRequest request, IInventorySettingsService settings, CancellationToken ct) =>
        TypedResults.Ok(await settings.UpdateAsync(request, ct));
}
