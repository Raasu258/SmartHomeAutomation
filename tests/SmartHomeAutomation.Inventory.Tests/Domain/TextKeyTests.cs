using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class TextKeyTests
{
    [Theory]
    [InlineData("Türk. Apfeltee")]
    [InlineData("TUERK APFELTEE")]
    [InlineData("turk apfeltee")]
    public void DifferentSpellings_HaveTheSameKey(string text) => Assert.Equal("TURKAPFELTEE", TextKey.Of(text));

    [Fact]
    public void DifferentSizes_StayDifferent() => Assert.NotEqual(TextKey.Of("MEHL 1KG"), TextKey.Of("MEHL 2KG"));

    [Fact]
    public void OnlyPunctuation_IsEmpty() => Assert.Equal("", TextKey.Of(" -*- "));
}
