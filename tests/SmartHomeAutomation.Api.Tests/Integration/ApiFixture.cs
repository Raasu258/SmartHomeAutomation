using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Startet einmal für alle Integrationstests: ein leeres Postgres im Container und dagegen die echte Api
// (alle Module, Migrationen, Fehlerbehandlung). Nur der Netzwerk-Teil fehlt, Requests gehen direkt in die App.
// Braucht Docker oder Podman.
public sealed class ApiFixture : IAsyncLifetime
{
    private PostgreSqlContainer _postgres = null!;
    private WebApplicationFactory<Program> _factory = null!;

    // Damit der Login-Test keine Schlüssel im Home-Verzeichnis ablegt.
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("smarthome-test-keys");

    public HttpClient Http { get; private set; } = null!;
    public IServiceProvider Services => _factory.Services;
    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        UsePodmanIfDockerIsMissing();

        // Gleiche Version wie in docker-compose.yml.
        _postgres = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();
        await _postgres.StartAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment("Development");   // migriert beim Start selbst
            web.UseSetting("ConnectionStrings:SmartHome", _postgres.GetConnectionString());
            web.ConfigureServices(services => services.AddDataProtection().PersistKeysToFileSystem(_keys));
        });
        Http = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        _keys.Delete(recursive: true);
    }

    // Dieselbe Api mit derselben Datenbank, aber anderer Konfiguration. Der Aufrufer muss sie wieder schließen.
    public WebApplicationFactory<Program> With(params (string Key, string Value)[] settings) =>
        _factory.WithWebHostBuilder(web =>
        {
            foreach (var (key, value) in settings)
                web.UseSetting(key, value);
        });

    // Testcontainers sucht nur nach Docker. Podman spricht dieselbe Sprache, hat aber einen anderen Socket.
    // Fehlt er: systemctl --user enable --now podman.socket
    private static void UsePodmanIfDockerIsMissing()
    {
        var podman = $"{Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR")}/podman/podman.sock";
        if (Environment.GetEnvironmentVariable("DOCKER_HOST") is null && !File.Exists("/var/run/docker.sock") && File.Exists(podman))
            Environment.SetEnvironmentVariable("DOCKER_HOST", $"unix://{podman}");
    }
}

// Alle Klassen mit [Collection(Name)] teilen sich die eine Fixture und laufen nacheinander.
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
