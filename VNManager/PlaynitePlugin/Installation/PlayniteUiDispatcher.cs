using System;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Transport;

namespace VnManager.PlaynitePlugin.Installation;

internal sealed class PlayniteUiDispatcher(IPlayniteAPI api) : IUiDispatcher
{
    public void BeginInvoke(Action action) => api.MainView.UIDispatcher.BeginInvoke(action);

    public T Invoke<T>(Func<T> action) => api.MainView.UIDispatcher.Invoke(action);
}
