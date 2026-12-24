using System.Runtime.CompilerServices;
using System.Text;

namespace SmartHomeAutomation.Localization;

// Nimmt $"'{name}' hat {amount:0.###}" entgegen, bevor daraus ein fertiger Satz wird, und trennt ihn in
//   Key    "'{0}' hat {1:0.###}"   zum Nachschlagen
//   Values [name, amount]          zum Einsetzen
// Die Methoden ruft der Compiler auf, nicht wir ("interpolated string handler").
[InterpolatedStringHandler]
public readonly ref struct TextTemplate(int literalLength, int formattedCount)
{
    private readonly StringBuilder _key = new(literalLength + formattedCount * 3);
    private readonly List<object?> _values = new(formattedCount);

    public string Key => _key.ToString();
    public object?[] Values => _values.ToArray();

    // Echte Klammern verdoppeln, sonst hielte string.Format sie für einen Platzhalter.
    public void AppendLiteral(string text) => _key.Append(text.Replace("{", "{{").Replace("}", "}}"));

    public void AppendFormatted<TValue>(TValue value, string? format = null)
    {
        _key.Append('{').Append(_values.Count).Append(format is null ? "" : $":{format}").Append('}');
        _values.Add(value);
    }
}
