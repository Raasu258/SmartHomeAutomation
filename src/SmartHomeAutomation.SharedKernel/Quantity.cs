using System.Runtime.CompilerServices;

namespace SmartHomeAutomation.SharedKernel;

// Regeln für Mengen (Zutaten, Packungsgrößen, später Bestand). Alle werden als numeric(10,3) gespeichert.
// Die Entity prüft vorher selbst, sonst rundet Postgres still (0,0004 → 0) oder wirft einen Overflow (→ 500).
public static class Quantity
{
    public const int Precision = 10;
    public const int Scale = 3;
    public const decimal Max = 9_999_999.999m;   // 7 Stellen vor, 3 nach dem Komma

    public static void ThrowIfInvalid(decimal amount, [CallerArgumentExpression(nameof(amount))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, Max, paramName);
        if (decimal.Round(amount, Scale) != amount)
            throw new ArgumentOutOfRangeException(paramName, amount, T($"Höchstens {Scale} Nachkommastellen."));
    }
}
