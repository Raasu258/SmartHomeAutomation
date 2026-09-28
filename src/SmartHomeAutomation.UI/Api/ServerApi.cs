namespace SmartHomeAutomation.UI.Api;

public sealed class ServerApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    // Wirft ApiException, wenn der Server nicht erreichbar oder nicht gesund ist.
    public Task PingAsync(CancellationToken ct = default) => GetAsync("api/health", ct);
}
