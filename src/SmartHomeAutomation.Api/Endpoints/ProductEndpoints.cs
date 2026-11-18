using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class ProductEndpoints
{
    private const string GetProductById = nameof(GetProductById);

    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/products").WithTags("Inventory: Products");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetProductById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapPost("/{id:guid}/archive", Archive);
        group.MapPost("/{id:guid}/restore", Restore);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<ProductDto>>> GetAll(
        IProductCatalog catalog, CancellationToken ct, bool foodOnly = false, bool includeArchived = false, Guid? categoryId = null, ProductOrigin? origin = null) =>
        TypedResults.Ok(await catalog.GetAllAsync(foodOnly, includeArchived, categoryId, origin, ct));

    private static async Task<Results<Ok<ProductDto>, NotFound>> GetById(
        Guid id, IProductCatalog catalog, CancellationToken ct) =>
        await catalog.GetByIdAsync(id, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<ProductDto>> Create(
        CreateProductRequest request, IProductCatalog catalog, CancellationToken ct)
    {
        var product = await catalog.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(product, GetProductById, new { id = product.Id });
    }

    private static async Task<Results<Ok<ProductDto>, NotFound>> Update(
        Guid id, UpdateProductRequest request, IProductCatalog catalog, CancellationToken ct) =>
        await catalog.UpdateAsync(id, request, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Archive(
        Guid id, IProductCatalog catalog, CancellationToken ct) =>
        await catalog.ArchiveAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Restore(
        Guid id, IProductCatalog catalog, CancellationToken ct) =>
        await catalog.RestoreAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
