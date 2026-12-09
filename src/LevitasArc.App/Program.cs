using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace LevitasArc.App;

/// <summary>
/// Custom entry point so only one Levitas Arc runs at a time (two would fight over the screen).
/// Launching it again just brings the first window to the front. Same approach as Purgo.
/// </summary>
public static class Program
{
    private const string InstanceKey = "OpifexStudios.LevitasArc.Main";

    [DllImport("ole32.dll")]
    private static extern uint CoWaitForMultipleObjects(uint dwFlags, uint dwMilliseconds, ulong nHandles, IntPtr[] pHandles, out uint dwIndex);

    [STAThread]
    private static int Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        if (RedirectToRunningInstance())
            return 0;

        Application.Start(_initParams =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }

    /// <summary>Returns true if Levitas Arc is already running and this launch was handed to it.</summary>
    private static bool RedirectToRunningInstance()
    {
        var keyInstance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (keyInstance.IsCurrent)
        {
            keyInstance.Activated += (_, _) => App.ShowMainWindowFromAnyThread();
            return false;
        }

        // Redirect on a worker thread, and wait in a COM-friendly way so this STA thread keeps pumping.
        var activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
        using var done = new ManualResetEvent(false);
        Task.Run(() =>
        {
            try { keyInstance.RedirectActivationToAsync(activationArgs).AsTask().Wait(); }
            finally { done.Set(); }
        });
        _ = CoWaitForMultipleObjects(0, 0xFFFFFFFF, 1, [done.SafeWaitHandle.DangerousGetHandle()], out _);
        return true;
    }
}
