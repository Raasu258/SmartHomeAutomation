using System.Runtime.CompilerServices;
using SmartHomeAutomation.Localization;

// In jedem Testprojekt dabei (tests/Directory.Build.props). Die Tests vergleichen mit deutschen Texten und Zahlen und
// sollen auf einem englischen Rechner genauso laufen.
internal static class TestLanguage
{
    [ModuleInitializer]
    internal static void UseGerman() => Languages.SetDefault("de");
}
