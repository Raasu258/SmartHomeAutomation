using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SmartHomeAutomation.Inventory.Application.Services;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Tests.Application;

// Ohne Internet: FakeServer spielt Open Food Facts. So bleiben die Tests schnell und hängen nicht von fremden Daten ab.
public class OpenFoodFactsLookupTests
{
    private const string Gtin = "4008400402222";

    [Fact]
    public async Task GermanNameAndPackageSize_AreUsed()
    {
        var (status, suggestion) = await FindAsync(HttpStatusCode.OK, """
            {"product":{"product_name":"Hazelnut spread","product_name_de":"Nutella","brands":"Ferrero,Nutella",
             "product_quantity":"500","product_quantity_unit":"g"}}
            """);

        Assert.Equal(ExternalLookupStatus.Found, status);
        Assert.Equal(new ProductSuggestionDto("Nutella", "Ferrero", 500, MeasuringUnit.Gram), suggestion);
    }

    [Fact]
    public async Task MissingFields_AreNotAnError()
    {
        var (status, suggestion) = await FindAsync(HttpStatusCode.OK, """{"product":{"product_name":"Brot","product_name_de":""}}""");

        Assert.Equal(ExternalLookupStatus.Found, status);
        Assert.Equal(new ProductSuggestionDto("Brot", null, null, null), suggestion);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"status":0}""")]
    [InlineData(HttpStatusCode.OK, """{"product":{"brands":"Ferrero"}}""")]   // Eintrag ohne Namen nützt nichts
    public async Task UnknownProduct_IsNotFound(HttpStatusCode code, string body)
    {
        Assert.Equal((ExternalLookupStatus.NotFound, null), await FindAsync(code, body));
    }

    // Der alte Fehler: Ein Ausfall sah genauso aus wie "Produkt unbekannt".
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(HttpStatusCode.OK, "<html>Wartung</html>")]
    public async Task BrokenServer_IsUnavailable(HttpStatusCode code, string body)
    {
        Assert.Equal((ExternalLookupStatus.Unavailable, null), await FindAsync(code, body));
    }

    [Fact]
    public async Task Timeout_IsUnavailable()
    {
        var lookup = Create(_ => throw new TaskCanceledException("Timeout"));

        Assert.Equal((ExternalLookupStatus.Unavailable, null), await lookup.FindAsync(Gtin));
    }

    private static Task<(ExternalLookupStatus, ProductSuggestionDto?)> FindAsync(HttpStatusCode code, string body) =>
        Create(_ => new HttpResponseMessage(code) { Content = new StringContent(body) }).FindAsync(Gtin);

    private static OpenFoodFactsLookup Create(Func<HttpRequestMessage, HttpResponseMessage> answer) => new(
        new HttpClient(new FakeServer(answer)) { BaseAddress = new Uri("https://off.test/") },
        NullLogger<OpenFoodFactsLookup>.Instance);

    private sealed class FakeServer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(answer(request));
    }
}
