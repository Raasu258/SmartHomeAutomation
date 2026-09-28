using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using SmartHomeAutomation.Api.Endpoints;
using SmartHomeAutomation.Api.Infrastructure;
using SmartHomeAutomation.Inventory;
using SmartHomeAutomation.Kitchen;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SmartHome")
                       ?? throw new InvalidOperationException("ConnectionString 'SmartHome' fehlt.");

builder.Services.AddInventoryModule(connectionString);
builder.Services.AddKitchenModule(connectionString);

// Enums als "Gram" statt 0 – in Requests und Responses.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    // Bequem beim Entwickeln: Schema wird beim Start aktuell gehalten.
    // In Produktion würde man Migrationen bewusst als eigenen Schritt ausführen.
    await app.Services.MigrateInventoryDatabaseAsync();
    await app.Services.MigrateKitchenDatabaseAsync();

    app.MapOpenApi();            // /openapi/v1.json
    app.MapScalarApiReference(); // /scalar – UI zum Ausprobieren
}

app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

app.MapProductEndpoints();
app.MapRecipeEndpoints();
app.MapJobEndpoints();

app.Run();
