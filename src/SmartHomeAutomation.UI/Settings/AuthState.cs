namespace SmartHomeAutomation.UI.Settings;

// Muss sich der Nutzer anmelden? Singleton, weil auch der HttpClient-Handler es setzt (UnauthorizedHandler).
public sealed class AuthState
{
    // Unknown: Der Server wurde noch nicht gefragt.
    public enum Status { Unknown, NotRequired, SignedOut, SignedIn }

    public Status Current { get; private set; } = Status.Unknown;

    public event Action? Changed;

    public void Set(Status status)
    {
        if (Current == status)
            return;
        Current = status;
        Changed?.Invoke();
    }
}
