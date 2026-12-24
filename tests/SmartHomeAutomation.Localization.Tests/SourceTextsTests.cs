namespace SmartHomeAutomation.Localization.Tests;

// Findet SourceTexts einen Text nicht, meldet TranslationTests eine Lücke nicht. Deshalb eigene Tests dafür.
public class SourceTextsTests
{
    [Theory]
    [InlineData(""" T("Speichern") """, "Speichern")]
    [InlineData(""" Label="@T("Menge")" """, "Menge")]
    [InlineData(""" Mark("Der Behälter ist leer.") """, "Der Behälter ist leer.")]
    [InlineData(""" T("Auf \"Neu\" tippen") """, "Auf \"Neu\" tippen")]
    [InlineData(""" T($"'{x.Name}' hat {amount:0.###} {unit.ToLabel()}") """, "'{0}' hat {1:0.###} {2}")]
    [InlineData(""" T($"{(ok ? "ja" : "nein")}, {string.Join(", ", list)}.") """, "{0}, {1}.")]
    [InlineData(""" T($"{{fest}} {x}") """, "{{fest}} {0}")]
    public void CSharp(string source, string expected) => Assert.Equal([expected], SourceTexts.Find(source, ".razor"));

    [Theory]
    [InlineData("t('Kochen')", "Kochen")]
    [InlineData("t`${s}× schneller, ${a ? 'x' : 'y'}`", "{0}× schneller, {1}")]
    public void JavaScript(string source, string expected) => Assert.Equal([expected], SourceTexts.Find(source, ".js"));

    [Theory]
    [InlineData("<button id=\"a\" data-t>Bauen</button>", "Bauen")]
    [InlineData("<a aria-label=\"Zurück\" data-t-label>x</a>", "Zurück")]
    public void Html(string source, string expected) => Assert.Equal([expected], SourceTexts.Find(source, ".html"));

    [Theory]
    [InlineData("<MudSelect T=\"Guid?\" />")]
    [InlineData("Get<T>(\"x\")")]
    [InlineData("T(error)")]
    public void IgnoresEverythingElse(string source) => Assert.Empty(SourceTexts.Find(source, ".razor"));

    [Theory]
    [InlineData("""<X Label="Menge" />""", "Menge")]
    [InlineData("""<X Label="@($"Menge ({unit})")" />""", "Menge ({0})")]
    [InlineData("<b>Menge</b>", "Menge")]
    public void FindsForgottenTexts(string source, string expected) => Assert.Equal([expected], SourceTexts.FindForgotten(source));

    [Theory]
    [InlineData("""<X Label="@T("Menge")" Text="@job.Name" Title="@($"{a} · {b}")">@T("Menge")</X>""")]
    [InlineData("<b>@name</b><i>·</i>")]
    public void TranslatedTexts_AreNotForgotten(string source) => Assert.Empty(SourceTexts.FindForgotten(source));
}
