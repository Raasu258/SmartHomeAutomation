using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace SmartHomeAutomation.Api.Auth;

// Login mit einem gemeinsamen Haushalts-Passwort. Bewusst keine Benutzerkonten: Alle dürfen dasselbe.
internal static class HouseholdAuth
{
    public const string LoginRateLimit = "login";
    public const string FingerprintClaim = "password";

    private const int LoginAttemptsPerMinute = 10;

    public static IServiceCollection AddHouseholdAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Auth").Get<AuthSettings>() ?? new AuthSettings();
        services.AddSingleton(settings);

        // Bremst das Durchprobieren von Passwörtern. Ein Zähler für alle zusammen, nicht pro IP: Hinter nginx haben
        // alle dieselbe. Wer schon angemeldet ist, merkt davon nichts.
        services.AddRateLimiter(options =>
        {
            options.AddFixedWindowLimiter(LoginRateLimit, limiter =>
            {
                limiter.PermitLimit = LoginAttemptsPerMinute;
                limiter.Window = TimeSpan.FromMinutes(1);
            });
            options.OnRejected = async (context, _) => await TypedResults
                .Problem(T("Zu viele Versuche. Bitte eine Minute warten."), statusCode: StatusCodes.Status429TooManyRequests)
                .ExecuteAsync(context.HttpContext);
        });

        if (!settings.IsEnabled)
        {
            // Sonst glaubt man, die API sei durch den Schlüssel geschützt, dabei steht sie offen.
            if (!string.IsNullOrWhiteSpace(settings.ApiKey))
                throw new InvalidOperationException("Auth:ApiKey ist gesetzt, aber Auth:Password fehlt. Ohne Passwort ist alles offen.");
            return services;
        }

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>(ApiKeyHandler.SchemeName, configureOptions: null)
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = "smarthome";
                // Der Browser schickt das Cookie nur mit, wenn die Anfrage von unserer eigenen Seite kommt.
                // Eine fremde Webseite kann also nichts im Namen des Nutzers auslösen (CSRF).
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.ExpireTimeSpan = TimeSpan.FromDays(90);
                options.SlidingExpiration = true;   // wer die App benutzt, bleibt angemeldet

                // Normalerweise leitet ASP.NET auf eine Login-Seite um. Die Oberfläche braucht stattdessen 401.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnValidatePrincipal = context =>
                {
                    if (context.Principal?.FindFirst(FingerprintClaim)?.Value != settings.PasswordFingerprint)
                        context.RejectPrincipal();
                    return Task.CompletedTask;
                };
            });

        // Fallback = gilt für jeden Endpunkt ohne eigene Angabe. So ist ein neuer Endpunkt automatisch geschützt,
        // offen ist nur, was ausdrücklich AllowAnonymous() sagt.
        services.AddAuthorizationBuilder().SetFallbackPolicy(
            new AuthorizationPolicyBuilder(CookieAuthenticationDefaults.AuthenticationScheme, ApiKeyHandler.SchemeName)
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }

    public static void UseHouseholdAuth(this WebApplication app)
    {
        if (app.Services.GetRequiredService<AuthSettings>().IsEnabled)
        {
            app.UseAuthentication();
            app.UseAuthorization();
        }
        else
        {
            app.Logger.LogWarning("Kein Auth:Password gesetzt. Jeder im Netzwerk kann alles lesen und ändern.");
        }
        app.UseRateLimiter();
    }
}
