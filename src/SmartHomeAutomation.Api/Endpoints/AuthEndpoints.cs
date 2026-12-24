using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Api.Auth;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("System").AllowAnonymous();

        group.MapGet("/", GetStatus);
        group.MapPost("/login", Login).RequireRateLimiting(HouseholdAuth.LoginRateLimit);
        group.MapPost("/logout", Logout);

        return app;
    }

    // Required false = kein Passwort eingerichtet, die Oberfläche zeigt keinen Login.
    private sealed record AuthStatus(bool Required, bool SignedIn);

    private sealed record LoginRequest(string Password);

    private static async Task<Ok<AuthStatus>> GetStatus(HttpContext http, AuthSettings settings)
    {
        var signedIn = settings.IsEnabled
            && (await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme)).Succeeded;
        return TypedResults.Ok(new AuthStatus(settings.IsEnabled, signedIn));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Login(LoginRequest request, HttpContext http, AuthSettings settings)
    {
        if (!settings.IsEnabled)
            return TypedResults.NoContent();
        if (!settings.IsPassword(request.Password))
            return TypedResults.Problem(T("Falsches Passwort."), statusCode: StatusCodes.Status401Unauthorized);

        var identity = new ClaimsIdentity(
            [new Claim(HouseholdAuth.FingerprintClaim, settings.PasswordFingerprint)], CookieAuthenticationDefaults.AuthenticationScheme);
        // IsPersistent: Das Cookie überlebt das Schließen des Browsers.
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> Logout(HttpContext http, AuthSettings settings)
    {
        if (settings.IsEnabled)
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.NoContent();
    }
}
