namespace VnManager.PlayniteInstallation.Transport;

public interface IOrchestratorWakeSignal
{
    void Signal();
}

public sealed class NamedOrchestratorWakeSignal(string eventName) : IOrchestratorWakeSignal
{
    public void Signal()
    {
        using var wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
        wakeEvent.Set();
    }
}
