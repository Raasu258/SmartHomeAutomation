using System.Text;

namespace SmartHomeAutomation.SharedKernel;

// Vergleichsschlüssel für Namen, die auf Kassenzetteln anders geschrieben sind als in der App:
// "Türk. Apfeltee", "TUERK APFELTEE" und "TURK APFELTEE" (Texterkennung ohne Punkte) ergeben alle "TURKAPFELTEE".
// Nur zum Vergleichen, nie zum Anzeigen oder Speichern.
public static class TextKey
{
    public static string Of(string text)
    {
        var key = new StringBuilder(text.Length);
        foreach (var c in text.ToUpperInvariant())
        {
            switch (c)
            {
                case 'Ä': key.Append('A'); break;
                case 'Ö': key.Append('O'); break;
                case 'Ü': key.Append('U'); break;
                case 'ß': key.Append("SS"); break;   // ToUpperInvariant lässt ß stehen
                default:
                    if (char.IsLetterOrDigit(c))
                        key.Append(c);
                    break;
            }
        }
        return key.Replace("AE", "A").Replace("OE", "O").Replace("UE", "U").ToString();
    }
}
