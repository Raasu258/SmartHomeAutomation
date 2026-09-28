namespace SmartHomeAutomation.UI.Settings;

// Wo liegt die API? Im Browser fest vorgegeben (gleicher Server wie die Webseite),
// in der App vom User einstellbar, weil die Adresse im Heimnetz je nach Setup anders ist.
public interface IServerSettings
{
    Uri BaseAddress { get; }
    bool IsEditable { get; }
    void Change(Uri baseAddress);
}
