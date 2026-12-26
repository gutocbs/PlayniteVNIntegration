namespace VnManager.PlayniteInstallation.Transport;

/// <summary>Runs work on the UI thread.</summary>
public interface IUiDispatcher
{
    /// <summary>Queues an action without waiting for it.</summary>
    void BeginInvoke(Action action);

    /// <summary>Runs a function on the UI thread and waits for its result.</summary>
    T Invoke<T>(Func<T> action);
}
