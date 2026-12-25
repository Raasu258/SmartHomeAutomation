using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Localization;
using Scalar.AspNetCore;
using SmartHomeAutomation.Api.Auth;
using SmartHomeAutomation.Api.Barcodes;
using SmartHomeAutomation.Api.Endpoints;
using SmartHomeAutomation.Api.Images;
using SmartHomeAutomation.Api.Infrastructure;
using SmartHomeAutomation.Api.Mqtt;
using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory;
using SmartHomeAutomation.Kitchen;
using SmartHomeAutomation.Localization;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SmartHome")
                       ?? throw new InvalidOperationException("ConnectionString 'SmartHome' fehlt.");

// Für Anfragen ohne Sprache und alles, was der Server von sich aus schreibt (Home Assistant). Siehe src/docu/languages.md.
var defaultLanguage = builder.Configuration["Language"] ?? "de";
Languages.SetDefault(defaultLanguage);

builder.Services.AddInventoryModule(connectionString);
builder.Services.AddKitchenModule(connectionString);

// Enums als "Gram" statt 0 – in Requests und Responses.
// allowIntegerValues: false → "diet": 99 ist ein 400 statt still ein ungültiger Enum-Wert.
// Die Entities prüfen trotzdem selbst (EnumGuard), denn nicht jeder Aufruf kommt über JSON.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

// Zustandslos und threadsicher, eine Instanz reicht.
builder.Services.AddSingleton<ImageProcessor>();

builder.Services.AddSingleton<BarcodePhotoReader>();

// Hält die Modelle der Texterkennung im Speicher, deshalb eine Instanz für die ganze Laufzeit.
builder.Services.AddSingleton<ReceiptTextReader>();

// Löscht zum Löschen vorgemerkte Produkte, sobald sie frei sind (stündlich).
builder.Services.AddHostedService<ProductPurgeWorker>();

// Meldet Einkaufsliste, Ablaufendes und Jobs an Home Assistant und verbindet die Küchenstationen.
// Nur aktiv, wenn Mqtt:Host gesetzt ist. Muss nach AddKitchenModule stehen.
builder.Services.AddMqtt(builder.Configuration);

builder.Services.AddHouseholdAuth(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();

// Nur nötig, wenn Web-Frontend und API unter verschiedenen Adressen laufen (z. B. "dotnet run" von beiden).
// Im Docker-Setup leitet nginx /api weiter, dann ist es dieselbe Adresse. Die App (Android) braucht kein CORS:
// CORS ist eine Browser-Regel, und die App ruft die API nativ auf.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Antwortet in der Sprache aus dem Header Accept-Language. Vor UseExceptionHandler, damit das auch für Fehler gilt.
var languages = Languages.All.Select(l => l.Code).ToArray();
app.UseRequestLocalization(options =>
{
    options.SetDefaultCulture(defaultLanguage).AddSupportedCultures(languages).AddSupportedUICultures(languages);
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
});
app.UseExceptionHandler();
app.UseCors();
app.UseHouseholdAuth();   // nach CORS: Die Vorab-Anfrage (OPTIONS) des Browsers bringt nie ein Cookie mit

if (app.Environment.IsDevelopment())
{
    // Bequem beim Entwickeln: Schema wird beim Start aktuell gehalten.
    // In Produktion würde man Migrationen bewusst als eigenen Schritt ausführen.
    await app.Services.MigrateInventoryDatabaseAsync();
    await app.Services.MigrateKitchenDatabaseAsync();
    await app.Services.UpdateSampleRecipesAsync();

    app.MapOpenApi();            // /openapi/v1.json
    app.MapScalarApiReference(); // /scalar – UI zum Ausprobieren
    app.MapDevEndpoints();       // /api/dev/seed, /api/dev/purge-products
}

app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

// Für "Verbindung testen" in der App und für Docker-Healthchecks.
app.MapGet("/api/health", () => TypedResults.Ok(new { status = "ok" })).WithTags("System").AllowAnonymous();
app.MapAuthEndpoints();

app.MapProductEndpoints();
app.MapStorageLocationEndpoints();
app.MapProductCategoryEndpoints();
app.MapStockEndpoints();
app.MapStoreEndpoints();
app.MapInventorySettingsEndpoints();
app.MapVariantEndpoints();
app.MapBarcodeEndpoints();
app.MapReceiptEndpoints();
app.MapRecipeEndpoints();
app.MapImageEndpoints();
app.MapJobEndpoints();
app.MapShoppingListEndpoints();
app.MapStationEndpoints();
app.MapRunEndpoints();

app.Run();
