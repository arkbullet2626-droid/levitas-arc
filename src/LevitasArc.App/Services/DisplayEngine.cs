using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Input;
using LevitasArc.Core.Presets;
using LevitasArc.Core.Profiles;
using LevitasArc.Core.Safety;
using LevitasArc.Core.Settings;

namespace LevitasArc.App.Services;

/// <summary>
/// Applies the user's looks to the screen and remembers them. Lives on the UI thread, because the
/// Windows colour filter belongs to the thread that turned it on, and the foreground hook reports there.
///
/// Which look is on screen:
///   1. Paused: nothing.
///   2. A look being edited on the Colour page: that one, so you see what you change.
///   3. A scene (preset switched on with the hotkey or Presets page), laid over 4 or 5.
///   4. A game profile whose game is in front.
///   5. Otherwise the default look.
///
/// When Levitas Arc quits, gamma and vibrance go back to how they were before it changed them
/// (the colour filter clears by itself), so the PC is never left changed.
/// </summary>
public sealed class DisplayEngine : IDisposable
{
    private readonly ScreenColorFilter _filter = new();
    private readonly List<string> _problems = new();
    private readonly Timer _saveTimer;
    private ForegroundWatcher? _watcher;
    private AppSettings _settings;
    private Look _applied = new();
    private bool _paused;
    private bool _editing;
    private string? _editProfileId;
    private string? _scenePresetId;
    private bool _disposed;

    public DisplayEngine()
    {
        _settings = AppSettings.Load();
        _saveTimer = new Timer(_ => SafeRun(() => _settings.Save()), null, Timeout.Infinite, Timeout.Infinite);
        Monitors = Core.Display.Monitors.List();
        VibranceSupported = SafeCheck(() => NvidiaVibrance.IsAvailable);

        // If Levitas Arc didn't close properly last time, put the screen back before doing anything else.
        if (RestorePoint.Load() != null) SafeRun(() => RestorePoint.RestoreAndClear());
    }

    public AppSettings Settings => _settings;
    public IReadOnlyList<MonitorInfo> Monitors { get; private set; }
    public bool VibranceSupported { get; }
    public MonitorInfo? PrimaryMonitor => Core.Display.Monitors.Primary(Monitors);

    /// <summary>Things that failed while applying, in plain words, for the UI to show.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>The game profile on screen right now, or null for the default look.</summary>
    public GameProfile? ActiveProfile { get; private set; }

    /// <summary>The program in front, as Windows names it (e.g. "cs2"), or null if unknown.</summary>
    public string? ForegroundProcess => _watcher?.Current;

    public bool IsPaused => _paused;

    /// <summary>The preset switched on as a scene, or null.</summary>
    public Preset? ActiveScene => _scenePresetId == null ? null : _settings.FindPreset(_scenePresetId);

    /// <summary>Raised after the look on screen is worked out again (profile switch, pause, edit).</summary>
    public event Action? StateChanged;

    public void RefreshMonitors() => Monitors = Core.Display.Monitors.List();

    /// <summary>Starts watching which game is in front and applies the right look. Call once at start.</summary>
    public void Start()
    {
        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += _ => Reapply();
        Reapply();
    }

    // ---- Editing ----

    /// <summary>
    /// The Colour page calls this while it's open, with the look being edited (null = default look),
    /// so that look is shown even though Levitas Arc, not the game, is in front.
    /// </summary>
    public void BeginEditing(string? profileId)
    {
        _editing = true;
        _editProfileId = profileId;
        Reapply();
    }

    public void EndEditing()
    {
        _editing = false;
        _editProfileId = null;
        Reapply();
    }

    public Look LookFor(string? profileId) => _settings.LookFor(profileId);

    public void SetColor(string? profileId, ColorSettings color, bool enabled)
    {
        var look = _settings.LookFor(profileId) with { Color = color.Clamped(), FilterEnabled = enabled };
        Update(_settings.WithLook(profileId, look));
    }

    public void SetMonitor(string? profileId, string deviceName, MonitorSettings m)
    {
        var look = _settings.LookFor(profileId).With(deviceName, m);
        Update(_settings.WithLook(profileId, look));
    }

    // ---- Profiles ----

    public GameProfile AddProfile(string name, string exeName)
    {
        // A new profile starts as a copy of the default look, so it begins from what the user already likes.
        var d = _settings.DefaultLook;
        var profile = new GameProfile
        {
            Name = name.Trim(),
            ExeName = exeName.Trim(),
            Look = d with { Monitors = new Dictionary<string, MonitorSettings>(d.Monitors) },
        };
        Update(_settings.WithProfile(profile));
        return profile;
    }

    public void SaveProfile(GameProfile profile) => Update(_settings.WithProfile(profile));

    public void DeleteProfile(string id) => Update(_settings.WithoutProfile(id));

    public void SetKeepRunningInTray(bool on) => Update(_settings with { KeepRunningInTray = on });

    public void SetHotkeys(HotkeySettings hotkeys) => Update(_settings with { Hotkeys = hotkeys });

    // ---- Presets and scenes ----

    public void SavePreset(Preset preset) => Update(_settings.WithPreset(preset));

    public void DeletePreset(string id)
    {
        if (_scenePresetId == id) _scenePresetId = null;
        Update(_settings.WithoutPreset(id));
    }

    /// <summary>Makes a preset from a saved look (null = default look).</summary>
    public Preset PresetFromLook(string name, string? profileId) =>
        Preset.FromLook(name, _settings.LookFor(profileId), PrimaryMonitor?.DeviceName);

    /// <summary>Copies a preset into a saved look for good (null = default look).</summary>
    public void UsePresetFor(string? profileId, Preset preset) =>
        Update(_settings.WithLook(profileId, preset.Over(_settings.LookFor(profileId), PrimaryMonitor?.DeviceName)));

    /// <summary>Shows a preset on top of whatever look is active, until turned off. Null turns the scene off.</summary>
    public void SetScene(string? presetId)
    {
        _scenePresetId = presetId == null || _settings.FindPreset(presetId) == null ? null : presetId;
        Reapply();
    }

    /// <summary>Steps to the next preset as a scene; after the last one, back to no scene. Returns the scene now on.</summary>
    public Preset? NextScene()
    {
        var all = _settings.AllPresets;
        int i = _scenePresetId == null ? -1 : all.ToList().FindIndex(p => p.Id == _scenePresetId);
        SetScene(i + 1 < all.Count ? all[i + 1].Id : null);
        return ActiveScene;
    }

    // ---- Pause and reset ----

    public void SetPaused(bool paused)
    {
        _paused = paused;
        Reapply();
    }

    /// <summary>Puts every setting back to normal and forgets looks and profiles.</summary>
    public void ResetEverything()
    {
        _settings = new AppSettings { KeepRunningInTray = _settings.KeepRunningInTray, Hotkeys = _settings.Hotkeys };
        _scenePresetId = null;
        _applied = new Look();
        SafeRun(() => _filter.Reset());
        SafeRun(() => RestorePoint.RestoreAndClear());
        Save();
        Reapply();
    }

    public VibranceInfo? Vibrance(string deviceName) =>
        VibranceSupported ? SafeCheck(() => NvidiaVibrance.Get(deviceName)) : null;

    // ---- Applying ----

    private void Update(AppSettings next)
    {
        _settings = next;
        Save();
        Reapply();
    }

    /// <summary>Works out which look belongs on screen and applies only what changed.</summary>
    public void Reapply()
    {
        if (_disposed) return;
        _problems.Clear();

        GameProfile? profile = null;
        Look target;
        if (_paused)
        {
            target = new Look { FilterEnabled = false };
        }
        else if (_editing)
        {
            profile = _editProfileId == null ? null : _settings.Profile(_editProfileId);
            target = _settings.LookFor(_editProfileId);
        }
        else
        {
            profile = ProfileMatcher.Find(_settings.Profiles, _watcher?.Current);
            target = profile?.Look ?? _settings.DefaultLook;
            if (ActiveScene is { } scene) target = scene.Over(target, PrimaryMonitor?.DeviceName);
        }

        ApplyLook(target);
        ActiveProfile = profile;
        StateChanged?.Invoke();
    }

    private void ApplyLook(Look target)
    {
        // Colour filter
        SafeRun(() =>
        {
            if (target.FilterEnabled) _filter.Apply(target.Color);
            else _filter.Reset();
        }, "The colour filter could not be applied.");

        // Put back whatever the previous look changed and this one doesn't.
        var restore = ProfileMatcher.ToRestore(_applied, target).ToList();
        if (restore.Count > 0)
        {
            var rp = SafeCheck(() => RestorePoint.Load());
            foreach (var (device, gamma, vibrance) in restore)
                SafeRun(() => rp?.RestoreMonitor(device, gamma, vibrance));
        }

        // Apply this look's monitor settings that differ from what's on screen.
        foreach (var (device, m) in target.Monitors)
        {
            if (m.IsEmpty || Equals(_applied.For(device), m)) continue;
            SafeRun(() => RestorePoint.CaptureIfMissing()); // save originals before the first change

            if (m.Gamma is double g)
            {
                bool ok = SafeCheck(() => GammaRamp.Set(device, GammaRamp.Build(g)));
                if (!ok) _problems.Add($"Windows refused gamma {g:0.00} on {device}. Try a value closer to 1.");
            }
            if (m.Vibrance is int v && VibranceSupported)
            {
                bool ok = SafeCheck(() => NvidiaVibrance.SetPercent(device, v));
                if (!ok) _problems.Add($"The NVIDIA driver refused vibrance on {device}.");
            }
        }

        _applied = target;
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
        if (_disposed) return;
        _disposed = true;
        _watcher?.Dispose();
        _saveTimer.Dispose();
        SafeRun(() => _settings.Save());
        SafeRun(() => RestorePoint.RestoreAndClear());
        _filter.Dispose();
    }
}
