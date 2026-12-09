using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Safety;
using LevitasArc.Core.Settings;

namespace LevitasArc.App.Services;

/// <summary>
/// Applies the user's settings to the screen and remembers them. Lives on the UI thread, because the
/// Windows colour filter belongs to the thread that turned it on.
///
/// While Levitas Arc is open, settings are applied. When it closes, gamma and vibrance go back to how
/// they were before it started (the colour filter clears by itself), so the PC is never left changed.
/// </summary>
public sealed class DisplayEngine : IDisposable
{
    private readonly ScreenColorFilter _filter = new();
    private AppSettings _settings;
    private readonly List<string> _problems = new();
    private readonly Timer _saveTimer;

    public DisplayEngine()
    {
        _settings = AppSettings.Load();
        _saveTimer = new Timer(_ => SafeRun(() => _settings.Save()), null, Timeout.Infinite, Timeout.Infinite);
        Monitors = Core.Display.Monitors.List();
        VibranceSupported = SafeCheck(() => NvidiaVibrance.IsAvailable);

        // If the app crashed last time, put the screen back before doing anything else.
        if (RestorePoint.Load() != null) SafeRun(() => RestorePoint.RestoreAndClear());
    }

    public AppSettings Settings => _settings;
    public IReadOnlyList<MonitorInfo> Monitors { get; private set; }
    public bool VibranceSupported { get; }

    /// <summary>Things that failed while applying, in plain words, for the UI to show.</summary>
    public IReadOnlyList<string> Problems => _problems;

    public MonitorInfo? PrimaryMonitor => Core.Display.Monitors.Primary(Monitors);

    public void RefreshMonitors() => Monitors = Core.Display.Monitors.List();

    /// <summary>Applies everything saved. Called once at start.</summary>
    public void ApplyAll()
    {
        _problems.Clear();
        ApplyColor();
        foreach (var m in Monitors) ApplyMonitor(m.DeviceName);
    }

    public void SetColor(ColorSettings color, bool enabled)
    {
        _problems.Clear();
        _settings = _settings with { Color = color.Clamped(), FilterEnabled = enabled };
        ApplyColor();
        Save();
    }

    public void SetMonitor(string deviceName, MonitorSettings m)
    {
        _problems.Clear();
        var before = _settings.For(deviceName);
        _settings = _settings.With(deviceName, m);

        // A setting switched back to "off" means: put that monitor back how Windows had it.
        bool restoreGamma = before.Gamma != null && m.Gamma == null;
        bool restoreVibrance = before.Vibrance != null && m.Vibrance == null;
        if (restoreGamma || restoreVibrance)
            SafeRun(() => RestorePoint.Load()?.RestoreMonitor(deviceName, restoreGamma, restoreVibrance));

        ApplyMonitor(deviceName);
        Save();
    }

    /// <summary>Puts every setting back to normal and forgets them.</summary>
    public void ResetEverything()
    {
        _settings = new AppSettings();
        SafeRun(() => _filter.Reset());
        SafeRun(() => RestorePoint.RestoreAndClear());
        Save();
    }

    public VibranceInfo? Vibrance(string deviceName) =>
        VibranceSupported ? SafeCheck(() => NvidiaVibrance.Get(deviceName)) : null;

    private void ApplyColor()
    {
        SafeRun(() =>
        {
            if (_settings.FilterEnabled) _filter.Apply(_settings.Color);
            else _filter.Reset();
        }, "The colour filter could not be applied.");
    }

    private void ApplyMonitor(string deviceName)
    {
        var m = _settings.For(deviceName);
        if (m.Vibrance == null && m.Gamma == null) return;

        // Save the originals before the first change, so closing the app can undo it.
        SafeRun(() => RestorePoint.CaptureIfMissing());

        if (m.Gamma is double g)
        {
            bool ok = SafeCheck(() => GammaRamp.Set(deviceName, GammaRamp.Build(g)));
            if (!ok) _problems.Add($"Windows refused gamma {g:0.00} on {deviceName}. Try a value closer to 1.");
        }
        if (m.Vibrance is int v && VibranceSupported)
        {
            bool ok = SafeCheck(() => NvidiaVibrance.SetPercent(deviceName, v));
            if (!ok) _problems.Add($"The NVIDIA driver refused vibrance on {deviceName}.");
        }
    }

    /// <summary>Sliders fire many changes a second, so saving waits until they settle for half a second.</summary>
    private void Save() => _saveTimer.Change(500, Timeout.Infinite);

    private void SafeRun(Action action, string? problem = null)
    {
        try { action(); }
        catch (Exception ex) { if (problem != null) _problems.Add($"{problem} ({ex.Message})"); }
    }

    private static T SafeCheck<T>(Func<T> f)
    {
        try { return f(); }
        catch { return default!; }
    }

    public void Dispose()
    {
        _saveTimer.Dispose();
        SafeRun(() => _settings.Save());
        SafeRun(() => RestorePoint.RestoreAndClear());
        _filter.Dispose();
    }
}
