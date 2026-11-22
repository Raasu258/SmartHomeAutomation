using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Variants;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class VariantEndpoints
{
    private const string GetVariantById = nameof(GetVariantById);

    public static IEndpointRouteBuilder MapVariantEndpoints(this IEndpointRouteBuilder app)
    {
        // Anlegen hängt am Produkt, weil eine Variante ohne Produkt nicht existiert.
        var perProduct = app.MapGroup("/api/inventory/products/{productId:guid}/variants").WithTags("Inventory: Variants");
        perProduct.MapGet("/", GetForProduct);
        perProduct.MapPost("/", Create);

        var group = app.MapGroup("/api/inventory/variants").WithTags("Inventory: Variants");
        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetVariantById);
        group.MapPut("/{id:guid}", Update);
        group.MapPost("/{id:guid}/move", Move);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<ProductVariantDto>>> GetAll(IProductVariantService variants, CancellationToken ct) =>
        TypedResults.Ok(await variants.GetAllAsync(ct: ct));

    // Leere Liste auch für unbekannte Produkte: Die Liste ist nur ein Filter, kein Unterobjekt-Abruf mit 404-Semantik.
    private static async Task<Ok<IReadOnlyList<ProductVariantDto>>> GetForProduct(
        Guid productId, IProductVariantService variants, CancellationToken ct) =>
        TypedResults.Ok(await variants.GetAllAsync(productId, ct));

    private static async Task<Results<CreatedAtRoute<ProductVariantDto>, NotFound>> Create(
        Guid productId, CreateProductVariantRequest request, IProductVariantService variants, CancellationToken ct) =>
        await variants.CreateAsync(productId, request, ct) is { } variant
            ? TypedResults.CreatedAtRoute(variant, GetVariantById, new { id = variant.Id })
            : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductVariantDto>, NotFound>> GetById(
        Guid id, IProductVariantService variants, CancellationToken ct) =>
        await variants.GetByIdAsync(id, ct) is { } variant ? TypedResults.Ok(variant) : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductVariantDto>, NotFound>> Update(
        Guid id, UpdateProductVariantRequest request, IProductVariantService variants, CancellationToken ct) =>
        await variants.UpdateAsync(id, request, ct) is { } variant ? TypedResults.Ok(variant) : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductVariantDto>, NotFound>> Move(
        Guid id, MoveProductVariantRequest request, IProductVariantService variants, CancellationToken ct) =>
        await variants.MoveAsync(id, request, ct) is { } variant ? TypedResults.Ok(variant) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IProductVariantService variants, CancellationToken ct) =>
        await variants.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
