using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartHomeAutomation.Simulator;

// Einstellungen über Umgebungsvariablen: Mqtt__Host, Mqtt__Port, Mqtt__Username, Mqtt__Password.
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton(builder.Configuration.GetSection("Mqtt").Get<SimulatorSettings>() ?? new SimulatorSettings());
builder.Services.AddHostedService<SimulatorWorker>();
builder.Build().Run();
