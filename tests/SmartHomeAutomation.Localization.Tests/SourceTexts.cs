using System.Text;
using System.Text.RegularExpressions;

namespace SmartHomeAutomation.Localization.Tests;

// Sucht im Quellcode alle Texte, die übersetzt werden: T("…"), T($"…"), Mark("…"), im JavaScript t('…') und t`…`,
// im HTML data-t. Ein kleiner Zeichen-für-Zeichen-Leser, weil ein regulärer Ausdruck an {(x ? "a" : "b")} scheitert.
internal static partial class SourceTexts
{
    // Text → Dateien, in denen er vorkommt
    public static ILookup<string, string> FindAll() => Search(Find, ".cs", ".razor", ".js", ".html");

    // Dasselbe für Texte, bei denen in einer Seite das T fehlt.
    public static ILookup<string, string> FindAllForgotten() => Search((source, _) => FindForgotten(source), ".razor");

    private static ILookup<string, string> Search(Func<string, string, IEnumerable<string>> find, params string[] extensions)
    {
        var src = Path.Combine(RepositoryRoot(), "src");
        return Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f)) && !Ignored().IsMatch(f))
            .SelectMany(f => find(File.ReadAllText(f), Path.GetExtension(f)).Select(text => (text, file: Path.GetRelativePath(src, f))))
            .ToLookup(x => x.text, x => x.file);
    }

    // Label="Menge", Label="@($"Menge ({x})")" und <b>Menge</b>. Findet nicht alles (z. B. Bedingungen), aber das Übliche.
    public static IEnumerable<string> FindForgotten(string source) => VisibleAttribute().Matches(source)
        .Select(m => Read(source, m.Index + m.Length, holeStart: m.Value.Contains('$') ? "{" : null))
        .Concat(TextBetweenTags().Matches(source).Select(m => m.Groups[1].Value.Trim()))
        .Where(text => text is not "SmartHome" and not "Open Food Facts" && !text.StartsWith('@') && !text.StartsWith("http")
                       && Word().IsMatch(Hole().Replace(text, "")));

    public static IEnumerable<string> Find(string source, string extension) => extension switch
    {
        ".html" => MarkedElement().Matches(source).Select(m => m.Groups[1].Value.Trim())
            .Concat(MarkedLabel().Matches(source).Select(m => m.Groups[1].Value)),
        ".js" => JavaScriptCall().Matches(source).Select(m => Read(source, m.Index + m.Length, holeStart: m.Value[^1] == '`' ? "${" : null)),
        _ => CSharpCall().Matches(source).Select(m => Read(source, m.Index + m.Length, holeStart: m.Value.Contains('$') ? "{" : null))
    };

    // Liest ab dem ersten Zeichen des Textes bis zu dem Anführungszeichen, mit dem er begonnen hat. Aus dem n-ten
    // {wert:format} wird {n:format}, wie in TextTemplate.
    private static string Read(string source, int start, string? holeStart)
    {
        var quote = source[start - 1];
        var text = new StringBuilder();
        var holes = 0;
        for (var i = start; source[i] != quote; i++)
        {
            if (source[i] == '\\')
                text.Append(source[++i] == 'n' ? '\n' : source[i]);
            else if (holeStart == "{" && source[i] is '{' or '}' && source[i + 1] == source[i])
                text.Append(source[i]).Append(source[++i]);
            else if (holeStart is not null && string.CompareOrdinal(source, i, holeStart, 0, holeStart.Length) == 0)
            {
                i = SkipHole(source, i + holeStart.Length, out var format);
                text.Append('{').Append(holes++).Append(holeStart == "{" ? format : "").Append('}');
            }
            else
                text.Append(source[i]);
        }
        return text.ToString();
    }

    // Gibt die Stelle der schließenden Klammer zurück. format enthält auch den Doppelpunkt.
    private static int SkipHole(string source, int i, out string format)
    {
        var depth = 0;
        var formatStart = -1;
        for (; depth > 0 || source[i] != '}'; i++)
        {
            switch (source[i])
            {
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}':
                    depth--;
                    break;
                case ':' when depth == 0 && formatStart < 0:
                    formatStart = i;
                    break;
                case '"' or '\'' or '`' when formatStart < 0:
                    var quote = source[i];
                    while (source[++i] != quote)
                        if (source[i] == '\\')
                            i++;
                    break;
            }
        }
        format = formatStart < 0 ? "" : source[formatStart..i];
        return i;
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!folder.EnumerateFiles("*.slnx").Any())
            folder = folder.Parent ?? throw new InvalidOperationException("Hauptordner des Projekts nicht gefunden.");
        return folder.FullName;
    }

    // Localization selbst zeigt nur Beispiele in Kommentaren, lib ist fremder Code (Three.js).
    [GeneratedRegex(@"[\\/](bin|obj|lib|lang|SmartHomeAutomation\.Localization)[\\/]")] private static partial Regex Ignored();
    [GeneratedRegex("""(?<![\w.])(T|Mark)\(\s*\$?["]""")] private static partial Regex CSharpCall();
    [GeneratedRegex(@"(?<![\w.$])t(\('|`)")] private static partial Regex JavaScriptCall();
    [GeneratedRegex("""\s(Label|DataLabel|Title|Text|SecondaryText|HelperText|ErrorText|Placeholder|aria-label)="(@\(\$["])?""")]
    private static partial Regex VisibleAttribute();
    [GeneratedRegex("""(?<=["\w/])>([^<>@{}=;()]+)</""")] private static partial Regex TextBetweenTags();
    [GeneratedRegex(@"\{[^}]*\}")] private static partial Regex Hole();
    [GeneratedRegex(@"\p{L}{2}")] private static partial Regex Word();
    [GeneratedRegex(@"<\w+[^>]*\sdata-t>([^<]+)<")] private static partial Regex MarkedElement();
    [GeneratedRegex(@"aria-label=""([^""]+)""\s+data-t-label")] private static partial Regex MarkedLabel();
}
