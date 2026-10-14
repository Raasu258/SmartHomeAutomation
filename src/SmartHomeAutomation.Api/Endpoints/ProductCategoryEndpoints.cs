using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Categories;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class ProductCategoryEndpoints
{
    private const string GetProductCategoryById = nameof(GetProductCategoryById);

    public static IEndpointRouteBuilder MapProductCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/categories").WithTags("Inventory: Kategorien");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetProductCategoryById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<ProductCategoryDto>>> GetAll(
        IProductCategoryService categories, CancellationToken ct) =>
        TypedResults.Ok(await categories.GetAllAsync(ct));

    private static async Task<Results<Ok<ProductCategoryDto>, NotFound>> GetById(
        Guid id, IProductCategoryService categories, CancellationToken ct) =>
        await categories.GetByIdAsync(id, ct) is { } category ? TypedResults.Ok(category) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<ProductCategoryDto>> Create(
        CreateProductCategoryRequest request, IProductCategoryService categories, CancellationToken ct)
    {
        var category = await categories.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(category, GetProductCategoryById, new { id = category.Id });
    }

    private static async Task<Results<Ok<ProductCategoryDto>, NotFound>> Update(
        Guid id, UpdateProductCategoryRequest request, IProductCategoryService categories, CancellationToken ct) =>
        await categories.UpdateAsync(id, request, ct) is { } category ? TypedResults.Ok(category) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IProductCategoryService categories, CancellationToken ct) =>
        await categories.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
