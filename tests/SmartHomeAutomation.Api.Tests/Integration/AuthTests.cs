using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SmartHomeAutomation.Api.Tests.Integration;

public class AuthTests(ApiFixture api) : ApiTest(api)
{
    private const string Products = $"{Inventory}/products";
    private const string Password = "geheim-123";

    private sealed record AuthStatus(bool Required, bool SignedIn);

    [Fact]
    public async Task WithoutPassword_EverythingIsOpen()
    {
        Assert.Equal(new AuthStatus(false, false), await GetAsync<AuthStatus>("/api/auth"));
        await AssertStatusAsync(await Http.GetAsync(Products), HttpStatusCode.OK);
    }

    [Fact]
    public async Task WithPassword_OnlyHealthAndLoginAreOpen()
    {
        await using var app = Api.With(("Auth:Password", Password));
        var http = app.CreateClient();

        await AssertStatusAsync(await http.GetAsync("/api/health"), HttpStatusCode.OK);
        Assert.Equal(new AuthStatus(true, false), await http.GetFromJsonAsync<AuthStatus>("/api/auth", Json));
        foreach (var url in new[] { Products, $"{Kitchen}/jobs", $"{Kitchen}/shopping-list", $"{Inventory}/images/{Guid.NewGuid()}", "/openapi/v1.json" })
            await AssertStatusAsync(await http.GetAsync(url), HttpStatusCode.Unauthorized);
        await AssertStatusAsync(await http.PostAsync("/api/dev/seed", null), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_OpensTheApi_UntilLogout()
    {
        await using var app = Api.With(("Auth:Password", Password));
        var http = app.CreateClient();   // merkt sich Cookies wie ein Browser

        await AssertStatusAsync(await LoginAsync(http, "falsch"), HttpStatusCode.Unauthorized);
        await AssertStatusAsync(await http.GetAsync(Products), HttpStatusCode.Unauthorized);

        await AssertStatusAsync(await LoginAsync(http, Password), HttpStatusCode.NoContent);
        await AssertStatusAsync(await http.GetAsync(Products), HttpStatusCode.OK);
        Assert.Equal(new AuthStatus(true, true), await http.GetFromJsonAsync<AuthStatus>("/api/auth", Json));

        await http.PostAsync("/api/auth/logout", null);
        await AssertStatusAsync(await http.GetAsync(Products), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangedPassword_SignsEveryoneOut()
    {
        await using var before = Api.With(("Auth:Password", Password));
        await using var after = Api.With(("Auth:Password", "neues-Passwort"));
        var options = new WebApplicationFactoryClientOptions { HandleCookies = false };
        var cookie = (await LoginAsync(before.CreateClient(options), Password)).Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        await AssertStatusAsync(await GetWithAsync(before.CreateClient(options), "Cookie", cookie), HttpStatusCode.OK);
        await AssertStatusAsync(await GetWithAsync(after.CreateClient(options), "Cookie", cookie), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ApiKey_WorksWithoutLogin()
    {
        await using var app = Api.With(("Auth:Password", Password), ("Auth:ApiKey", "maschinen-schluessel"));

        await AssertStatusAsync(await GetWithAsync(app.CreateClient(), "X-Api-Key", "maschinen-schluessel"), HttpStatusCode.OK);
        await AssertStatusAsync(await GetWithAsync(app.CreateClient(), "X-Api-Key", "falsch"), HttpStatusCode.Unauthorized);
        // Das Passwort ist kein Schlüssel und umgekehrt.
        await AssertStatusAsync(await GetWithAsync(app.CreateClient(), "X-Api-Key", Password), HttpStatusCode.Unauthorized);
        await AssertStatusAsync(await LoginAsync(app.CreateClient(), "maschinen-schluessel"), HttpStatusCode.Unauthorized);
    }

    // Ohne eingerichteten Schlüssel darf ein leerer Header nicht als "stimmt überein" gelten.
    [Fact]
    public async Task EmptyApiKey_IsRejected()
    {
        await using var app = Api.With(("Auth:Password", Password), ("Auth:ApiKey", ""));

        await AssertStatusAsync(await GetWithAsync(app.CreateClient(), "X-Api-Key", ""), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void ApiKeyWithoutPassword_DoesNotStart()
    {
        using var app = Api.With(("Auth:ApiKey", "maschinen-schluessel"));

        Assert.Throws<InvalidOperationException>(() => app.CreateClient());
    }

    [Fact]
    public async Task GuessingPasswords_IsSlowedDown()
    {
        await using var app = Api.With(("Auth:Password", Password));
        var http = app.CreateClient();

        for (var i = 0; i < 10; i++)
            await AssertStatusAsync(await LoginAsync(http, $"versuch-{i}"), HttpStatusCode.Unauthorized);

        await AssertStatusAsync(await LoginAsync(http, Password), HttpStatusCode.TooManyRequests);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient http, string password) =>
        http.PostAsJsonAsync("/api/auth/login", new { password });

    private static Task<HttpResponseMessage> GetWithAsync(HttpClient http, string header, string value)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Products);
        request.Headers.Add(header, value);
        return http.SendAsync(request);
    }
}
