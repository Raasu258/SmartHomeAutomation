using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartHomeAutomation.Api.Images;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Api.Endpoints;

// Bilder für Produkte und Rezepte. Hochladen: PUT als multipart/form-data mit dem Feld "file".
// Abrufen: GET .../images/{imageId}?size=Thumbnail|Full. Ein neues Bild bekommt eine neue Id,
// deshalb darf der Browser jedes Bild unter seiner URL dauerhaft cachen.
internal static class ImageEndpoints
{
    private const string ImmutableCache = "public, max-age=31536000, immutable";

    public static IEndpointRouteBuilder MapImageEndpoints(this IEndpointRouteBuilder app)
    {
        var products = app.MapGroup("/api/inventory").WithTags("Inventory: Products");
        Upload(products.MapPut("/products/{id:guid}/image", SetProductImage));
        products.MapDelete("/products/{id:guid}/image", RemoveProductImage);
        products.MapGet("/images/{imageId:guid}", GetProductImage);

        var recipes = app.MapGroup("/api/kitchen").WithTags("Kitchen: Recipes");
        Upload(recipes.MapPut("/recipes/{id:guid}/image", SetRecipeImage));
        recipes.MapDelete("/recipes/{id:guid}/image", RemoveRecipeImage);
        recipes.MapGet("/images/{imageId:guid}", GetRecipeImage);

        return app;
    }

    // Antiforgery schützt Formulare vor CSRF, wenn der Browser automatisch Cookies mitschickt.
    // Diese API hat keine Cookie-Anmeldung, also gibt es nichts zu schützen. Ohne das Abschalten
    // lehnt ASP.NET Endpunkte mit IFormFile ab, weil keine Antiforgery-Middleware läuft.
    // RequestSizeLimit: Kestrel bricht zu große Uploads schon beim Lesen ab, nicht erst nach 30 MB (Standard).
    private static void Upload(RouteHandlerBuilder endpoint) => endpoint
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(ImageProcessor.MaxUploadBytes + 64 * 1024));  // + Platz für den multipart-Rahmen

    private static async Task<Results<Ok<ProductDto>, NotFound>> SetProductImage(
        Guid id, IFormFile file, ImageProcessor processor, IProductImageService images, CancellationToken ct)
    {
        var image = processor.Process(await ReadAllBytesAsync(file, ct));
        return await images.SetImageAsync(id, image, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<ProductDto>, NotFound>> RemoveProductImage(
        Guid id, IProductImageService images, CancellationToken ct) =>
        await images.RemoveImageAsync(id, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound();

    private static async Task<Results<FileContentHttpResult, NotFound>> GetProductImage(
        Guid imageId, HttpResponse response, IProductImageService images, CancellationToken ct, string? size = null) =>
        ToFile(await images.GetImageAsync(imageId, ParseVariant(size), ct), response);

    private static async Task<Results<Ok<RecipeDto>, NotFound>> SetRecipeImage(
        Guid id, IFormFile file, ImageProcessor processor, IRecipeImageService images, CancellationToken ct)
    {
        var image = processor.Process(await ReadAllBytesAsync(file, ct));
        return await images.SetImageAsync(id, image, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<RecipeDto>, NotFound>> RemoveRecipeImage(
        Guid id, IRecipeImageService images, CancellationToken ct) =>
        await images.RemoveImageAsync(id, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();

    private static async Task<Results<FileContentHttpResult, NotFound>> GetRecipeImage(
        Guid imageId, HttpResponse response, IRecipeImageService images, CancellationToken ct, string? size = null) =>
        ToFile(await images.GetImageAsync(imageId, ParseVariant(size), ct), response);

    // Selbst geparst statt als Enum-Parameter: ASP.NET bindet Enums aus der URL mit exakter Schreibweise
    // ("?size=full" wäre ein 400) und nimmt auch Zahlen an ("?size=7").
    private static ImageVariant ParseVariant(string? size) => size?.ToLowerInvariant() switch
    {
        null or "thumbnail" => ImageVariant.Thumbnail,
        "full" => ImageVariant.Full,
        _ => throw new ArgumentException(T($"Unbekannte Größe '{size}'. Erlaubt: thumbnail, full.")),
    };

    private static Results<FileContentHttpResult, NotFound> ToFile(ImageContent? image, HttpResponse response)
    {
        if (image is null)
            return TypedResults.NotFound();

        response.Headers.CacheControl = ImmutableCache;
        return TypedResults.File(image.Data, image.ContentType);
    }

    private static async Task<byte[]> ReadAllBytesAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > ImageProcessor.MaxUploadBytes)
            throw new ArgumentException(T($"Die Datei ist zu groß (höchstens {ImageProcessor.MaxUploadBytes / 1024 / 1024} MB)."));

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
