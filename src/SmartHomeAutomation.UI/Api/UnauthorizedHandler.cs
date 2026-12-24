using System.Net;
using SmartHomeAutomation.UI.Settings;

namespace SmartHomeAutomation.UI.Api;

// Sitzt vor jedem API-Aufruf. Antwortet der Server mit 401 (Anmeldung abgelaufen, Passwort geändert), zeigt das Layout
// wieder den Login. So muss sich keine einzelne Seite darum kümmern.
internal sealed class UnauthorizedHandler(AuthState auth) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var response = await base.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            auth.Set(AuthState.Status.SignedOut);
        return response;
    }
}
