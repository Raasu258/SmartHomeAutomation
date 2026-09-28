namespace SmartHomeAutomation.UI.Settings;

public sealed class FixedServerSettings(Uri baseAddress) : IServerSettings
{
    public Uri BaseAddress { get; } = ServerAddress.Normalize(baseAddress);
    public bool IsEditable => false;

    public void Change(Uri baseAddress) =>
        throw new NotSupportedException("Die Server-Adresse ist in dieser Umgebung fest vorgegeben.");
}
