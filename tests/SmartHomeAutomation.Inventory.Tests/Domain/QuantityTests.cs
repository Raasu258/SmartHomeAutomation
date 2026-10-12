using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

// Mengen werden als numeric(10,3) gespeichert. Was da nicht exakt hineinpasst, lehnt schon die Entity ab.
public class QuantityTests
{
    [Theory]
    [InlineData("0.001")]
    [InlineData("1.5")]
    [InlineData("9999999.999")]
    public void Storable_IsAccepted(string amount) => Quantity.ThrowIfInvalid(Dec(amount));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0004")]       // würde in der DB zu 0
    [InlineData("10000000")]     // Overflow in der DB
    public void NotStorable_Throws(string amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Quantity.ThrowIfInvalid(Dec(amount)));

    [Fact]
    public void TrailingZeros_AreFine()
    {
        // 1.5000m hat intern Scale 4, ist aber derselbe Wert wie 1.5. Geprüft wird der Wert, nicht die Schreibweise.
        Quantity.ThrowIfInvalid(1.5000m);
    }

    [Fact]
    public void ParamName_IsTheArgumentExpression()
    {
        decimal packageSize = 0;
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => Quantity.ThrowIfInvalid(packageSize));
        Assert.Equal("packageSize", ex.ParamName);
    }

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
