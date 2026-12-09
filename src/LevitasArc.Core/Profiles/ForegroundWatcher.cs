using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LevitasArc.Core.Profiles;

/// <summary>
/// Tells you which program is in front, using a Windows event hook (no polling, no access to the
/// program itself). Create it on a thread with a message loop, such as the UI thread; the event is
/// raised on that thread.
/// </summary>
public sealed class ForegroundWatcher : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventProc proc, uint pid, uint tid, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    private readonly WinEventProc _proc; // kept in a field so the garbage collector can't free it
    private IntPtr _hook;
    private readonly uint _ownPid = (uint)Environment.ProcessId;

    /// <summary>Raised with the process name (e.g. "cs2") when another program comes to the front.</summary>
    public event Action<string>? ForegroundChanged;

    /// <summary>The last program in front other than Levitas Arc itself.</summary>
    public string? Current { get; private set; }

    public ForegroundWatcher()
    {
        _proc = OnEvent;
        // Skip our own window, so opening Levitas Arc doesn't count as leaving the game.
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        Current = NameOf(GetForegroundWindow());
    }

    private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        string? name = NameOf(hwnd);
        if (name == null || name == Current) return;
        Current = name;
        ForegroundChanged?.Invoke(name);
    }

    private string? NameOf(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == _ownPid) return null;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch
        {
            return null; // the process ended, or Windows won't say
        }
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }
}
