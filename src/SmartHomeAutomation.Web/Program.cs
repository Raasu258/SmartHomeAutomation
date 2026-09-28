using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SmartHomeAutomation.UI;
using SmartHomeAutomation.UI.Settings;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Im Container leitet nginx /api an den Api-Container weiter: API und Webseite haben dieselbe Adresse.
// Bei "dotnet run" laufen beide getrennt, dann steht die API-Adresse in wwwroot/appsettings.Development.json.
var apiBaseUrl = builder.Configuration["ApiBaseUrl"];
var apiBase = string.IsNullOrWhiteSpace(apiBaseUrl)
    ? new Uri(builder.HostEnvironment.BaseAddress)
    : new Uri(apiBaseUrl);

builder.Services.AddSmartHomeUi(new FixedServerSettings(apiBase));

await builder.Build().RunAsync();
