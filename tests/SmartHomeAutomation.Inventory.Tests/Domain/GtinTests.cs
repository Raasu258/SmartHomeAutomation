using SmartHomeAutomation.Inventory.Domain;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class GtinTests
{
    [Theory]
    [InlineData("4006381333931")]   // EAN-13 (Stabilo, Standardbeispiel)
    [InlineData("96385074")]        // EAN-8
    [InlineData("0036000291452")]   // UPC-A 036000291452, auf 13 Stellen gebracht
    [InlineData("10012345678902")]  // GTIN-14 (Umkarton)
    public void IsValid_CorrectCheckDigit_True(string code) =>
        Assert.True(Gtin.IsValid(code));

    [Theory]
    [InlineData("4006381333932")]   // letzte Ziffer falsch
    [InlineData("4006381333913")]   // zwei Ziffern vertauscht: Genau dafür gibt es die Prüfziffer
    [InlineData("400638133393")]    // 12 Stellen ohne Normalize
    [InlineData("40063813339A1")]   // Buchstabe
    [InlineData("1234567")]         // zu kurz
    [InlineData("")]
    public void IsValid_Invalid_False(string code) =>
        Assert.False(Gtin.IsValid(code));

    [Theory]
    [InlineData("036000291452", "0036000291452")]    // UPC-A → EAN-13
    [InlineData("  4006381333931 ", "4006381333931")] // Leerzeichen vom Scanner/Kopieren
    [InlineData("4006381333931", "4006381333931")]   // EAN-13 bleibt
    [InlineData("REWE-123456789", "REWE-123456789")] // kein reiner Ziffern-Code → unverändert
    public void Normalize(string input, string expected) =>
        Assert.Equal(expected, Gtin.Normalize(input));

    [Theory]
    [InlineData("2112345000004")]   // 20–29: Laden-Etikett (Käsetheke, Waage)
    [InlineData("0212345678905")]   // 02: Variable Menge (UPC mit 2 vorne)
    [InlineData("0412345678903")]   // 04: firmenintern
    [InlineData("21234567")]        // EAN-8 mit 2
    [InlineData("01234565")]        // EAN-8 mit 0
    public void IsRestricted_StoreInternalPrefixes_True(string code) =>
        Assert.True(Gtin.IsRestricted(code));

    [Theory]
    [InlineData("4006381333931")]   // Deutschland (400–440)
    [InlineData("0036000291452")]   // USA, normaler UPC
    [InlineData("96385074")]
    public void IsRestricted_RegularGtin_False(string code) =>
        Assert.False(Gtin.IsRestricted(code));
}
