using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartHomeAutomation.UI.Api;

// Gemeinsame HTTP-Logik: JSON wie in der API, Fehler als ApiException mit lesbarer Meldung aus ProblemDetails.
public abstract class ApiClientBase(IHttpClientFactory factory)
{
    public const string HttpClientName = "SmartHomeApi";

    // Gleiche Einstellungen wie die API: camelCase und Enums als Text.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected async Task GetAsync(string url, CancellationToken ct)
    {
        using var _ = await SendAsync(http => http.GetAsync(url, ct));
    }

    protected async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        using var response = await SendAsync(http => http.GetAsync(url, ct));
        return await ReadAsync<T>(response, ct);
    }

    // Für GET /{id}: 404 ist hier kein Fehler, sondern "gibt es nicht".
    protected async Task<T?> FindAsync<T>(string url, CancellationToken ct) where T : class
    {
        using var response = await SendAsync(http => http.GetAsync(url, ct), allowNotFound: true);
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync<T>(response, ct);
    }

    protected async Task<T> PostAsync<T>(string url, object body, CancellationToken ct)
    {
        using var response = await SendAsync(http => http.PostAsJsonAsync(url, body, Json, ct));
        return await ReadAsync<T>(response, ct);
    }

    protected async Task PostAsync(string url, CancellationToken ct)
    {
        using var _ = await SendAsync(http => http.PostAsync(url, content: null, ct));
    }

    // Body hin, keiner zurück (204), z. B. Bestand verbrauchen.
    protected async Task PostAsync(string url, object body, CancellationToken ct)
    {
        using var _ = await SendAsync(http => http.PostAsJsonAsync(url, body, Json, ct));
    }

    protected async Task<T> PutAsync<T>(string url, object body, CancellationToken ct)
    {
        using var response = await SendAsync(http => http.PutAsJsonAsync(url, body, Json, ct));
        return await ReadAsync<T>(response, ct);
    }

    protected async Task PutAsync(string url, object body, CancellationToken ct)
    {
        using var _ = await SendAsync(http => http.PutAsJsonAsync(url, body, Json, ct));
    }

    protected async Task DeleteAsync(string url, CancellationToken ct)
    {
        using var _ = await SendAsync(http => http.DeleteAsync(url, ct));
    }

    // Wenn der Erfolgs-Status selbst die Antwort ist: Produkt löschen gibt 204 (weg) oder 202 (vorgemerkt).
    protected async Task<HttpStatusCode> DeleteWithStatusAsync(string url, CancellationToken ct)
    {
        using var response = await SendAsync(http => http.DeleteAsync(url, ct));
        return response.StatusCode;
    }

    protected async Task<T> DeleteAsync<T>(string url, CancellationToken ct)
    {
        using var response = await SendAsync(http => http.DeleteAsync(url, ct));
        return await ReadAsync<T>(response, ct);
    }

    // Datei-Upload als multipart/form-data, wie ein HTML-Formular mit <input type="file" name="file">.
    // Der Feldname muss zum Parameternamen in der API passen (IFormFile file).
    protected async Task<T> PutFileAsync<T>(string url, byte[] data, string contentType, string fileName, CancellationToken ct)
    {
        using var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { file, "file", fileName } };

        using var response = await SendAsync(http => http.PutAsync(url, form, ct));
        return await ReadAsync<T>(response, ct);
    }

    // Gleich wie PutFileAsync, nur POST -- für Endpunkte, die keine bestehende Ressource ersetzen,
    // sondern aus der Datei etwas Neues berechnen (z. B. Kassenzettel-Texterkennung).
    protected async Task<T> PostFileAsync<T>(string url, byte[] data, string contentType, string fileName, CancellationToken ct)
    {
        using var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { file, "file", fileName } };

        using var response = await SendAsync(http => http.PostAsync(url, form, ct));
        return await ReadAsync<T>(response, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpClient, Task<HttpResponseMessage>> send, bool allowNotFound = false)
    {
        HttpResponseMessage response;
        try
        {
            // Pro Aufruf neu holen: Die Factory liest dabei die aktuelle Server-Adresse (siehe UiServiceCollectionExtensions).
            response = await send(factory.CreateClient(HttpClientName));
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(T($"Server nicht erreichbar ({ex.Message})."), statusCode: 0);
        }

        if (response.IsSuccessStatusCode || (allowNotFound && response.StatusCode == HttpStatusCode.NotFound))
            return response;

        using (response)
        {
            var problem = await TryReadProblemAsync(response);
            var message = problem?.Detail ?? problem?.Title ?? T($"Fehler {(int)response.StatusCode} ({response.ReasonPhrase}).");
            throw new ApiException(message, (int)response.StatusCode);
        }
    }

    private static async Task<TBody> ReadAsync<TBody>(HttpResponseMessage response, CancellationToken ct) =>
        await response.Content.ReadFromJsonAsync<TBody>(Json, ct)
        ?? throw new ApiException(T("Leere Antwort vom Server."), (int)response.StatusCode);

    private static async Task<ProblemBody?> TryReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemBody>(Json);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;  // kein JSON, z. B. HTML-Fehlerseite eines Proxys
        }
    }

    private sealed record ProblemBody(string? Title, string? Detail);
}
