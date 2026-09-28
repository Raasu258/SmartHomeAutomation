namespace SmartHomeAutomation.UI.Api;

// StatusCode 0 = Server gar nicht erreichbar.
public sealed class ApiException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public bool IsUnreachable => StatusCode == 0;
}
