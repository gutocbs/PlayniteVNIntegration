using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace VnManager.PlaynitePlugin.Tests;

internal static class StaThread
{
    /// <summary>WPF controls can only be created on a single-threaded apartment.</summary>
    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
