using System.Runtime.InteropServices;
using LevitasArc.Core.Input;

namespace LevitasArc.App.Services;

public enum HotkeyAction { Pause = 1, NextScene = 2, Open = 3 }

/// <summary>
/// Registers Levitas Arc's global hotkeys with Windows. They work while a game is in front.
/// Must be used on the thread that created the window, i.e. the UI thread.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    private readonly IntPtr _hwnd;
    private readonly HashSet<int> _registered = new();

    public HotkeyService(IntPtr hwnd) => _hwnd = hwnd;

    /// <summary>Actions whose keys couldn't be registered, with the reason in plain words.</summary>
    public Dictionary<HotkeyAction, string> Problems { get; } = new();

    /// <summary>Registers the given hotkeys, replacing any registered before.</summary>
    public void Apply(HotkeySettings settings)
    {
        UnregisterAll();
        Problems.Clear();
        Register(HotkeyAction.Pause, settings.Pause);
        Register(HotkeyAction.NextScene, settings.NextScene);
        Register(HotkeyAction.Open, settings.Open);
    }

    private void Register(HotkeyAction action, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return; // turned off
        var hk = Hotkey.Parse(text);
        if (hk == null) { Problems[action] = $"\"{text}\" isn't a key combination Levitas Arc understands."; return; }
        if (hk.Value.Problem() is { } why) { Problems[action] = why; return; }
        if (RegisterHotKey(_hwnd, (int)action, (uint)hk.Value.Modifiers | MOD_NOREPEAT, (uint)hk.Value.Key))
            _registered.Add((int)action);
        else
            Problems[action] = $"{hk.Value} is already used by another program. Pick a different combination.";
    }

    public void UnregisterAll()
    {
        foreach (int id in _registered) UnregisterHotKey(_hwnd, id);
        _registered.Clear();
    }

    public void Dispose() => UnregisterAll();
}
