using SmartHomeAutomation.UI.Settings;

namespace SmartHomeAutomation.UI.Api;

// Das Login-Cookie verwaltet der Browser selbst, die App sieht es nie.
public sealed class AuthApi(IHttpClientFactory factory, AuthState state) : ApiClientBase(factory)
{
    private const string Base = "api/auth";

    private sealed record AuthStatus(bool Required, bool SignedIn);

    public async Task LoadAsync(CancellationToken ct = default)
    {
        var status = await GetAsync<AuthStatus>(Base, ct);
        state.Set(status switch
        {
            { Required: false } => AuthState.Status.NotRequired,
            { SignedIn: true } => AuthState.Status.SignedIn,
            _ => AuthState.Status.SignedOut,
        });
    }

    // Falsches Passwort oder zu viele Versuche → ApiException mit lesbarer Meldung.
    public async Task LoginAsync(string password, CancellationToken ct = default)
    {
        await PostAsync($"{Base}/login", new { password }, ct);
        state.Set(AuthState.Status.SignedIn);
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        await PostAsync($"{Base}/logout", ct);
        state.Set(AuthState.Status.SignedOut);
    }
}
