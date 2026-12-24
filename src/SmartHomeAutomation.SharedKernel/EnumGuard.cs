using System.Runtime.CompilerServices;

namespace SmartHomeAutomation.SharedKernel;

public static class EnumGuard
{
    // Ein Enum ist in C# nur eine Zahl: (DietType)99 kompiliert und kommt auch per JSON ("diet": 99) herein.
    // Ohne diese Prüfung landet so ein Wert in der DB und verfälscht z. B. die Min-Berechnung der Ernährungsform.
    public static void ThrowIfUndefined<TEnum>(TEnum value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(paramName, value, T($"Unbekannter Wert für {typeof(TEnum).Name}."));
    }
}
