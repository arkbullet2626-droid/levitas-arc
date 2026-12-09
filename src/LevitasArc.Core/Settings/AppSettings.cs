using System.Text.Json;
using System.Text.Json.Serialization;
using LevitasArc.Core.Color;
using LevitasArc.Core.Input;
using LevitasArc.Core.Presets;

namespace LevitasArc.Core.Settings;

/// <summary>Settings for one monitor. Null means "leave as Windows has it".</summary>
public sealed record MonitorSettings
{
    /// <summary>NVIDIA vibrance, 0 to 100.</summary>
    public int? Vibrance { get; set; }

    /// <summary>Gamma, 0.5 to 2.0. 1 = normal.</summary>
    public double? Gamma { get; set; }

    public bool IsEmpty => Vibrance == null && Gamma == null;
}

/// <summary>A complete set of screen settings: the colour filter plus per-monitor vibrance and gamma.</summary>
public sealed record Look
{
    public bool FilterEnabled { get; set; } = true;
    public ColorSettings Color { get; set; } = ColorSettings.Default;

    /// <summary>Keyed by Windows device name, e.g. \\.\DISPLAY2.</summary>
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = new();

    public MonitorSettings For(string deviceName) =>
        Monitors.TryGetValue(deviceName, out var m) ? m : new MonitorSettings();

    public Look With(string deviceName, MonitorSettings m)
    {
        var copy = new Dictionary<string, MonitorSettings>(Monitors);
        if (m.IsEmpty) copy.Remove(deviceName); else copy[deviceName] = m;
        return this with { Monitors = copy };
    }

    /// <summary>True when applying this look changes nothing on screen.</summary>
    public bool IsNeutral => (!FilterEnabled || Color.Clamped().ToMatrix().IsIdentity()) && Monitors.Values.All(m => m.IsEmpty);

    public Look Clamped() => this with { Color = Color.Clamped() };
}

/// <summary>A look that switches on while a particular game is the active window.</summary>
public sealed record GameProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>What the user calls it, e.g. "Counter-Strike 2".</summary>
    public string Name { get; set; } = "";

    /// <summary>The game's program file, e.g. "cs2.exe".</summary>
    public string ExeName { get; set; } = "";

    public bool Enabled { get; set; } = true;

    public Look Look { get; set; } = new();
}

/// <summary>Everything Levitas Arc remembers between runs. Stored as JSON in the user's app data.</summary>
public sealed record AppSettings
{
    public int SchemaVersion { get; set; } = 2;

    // The default look lives at the top level so settings saved by version 0.2 still load.

    /// <summary>Whether the whole-screen colour filter is on (default look).</summary>
    public bool FilterEnabled { get; set; } = true;

    /// <summary>Colour filter values (default look).</summary>
    public ColorSettings Color { get; set; } = ColorSettings.Default;

    /// <summary>Per-monitor settings (default look), keyed by Windows device name.</summary>
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = new();

    /// <summary>Per-game looks.</summary>
    public List<GameProfile> Profiles { get; set; } = new();

    /// <summary>Closing the window keeps Levitas Arc running in the notification area.</summary>
    public bool KeepRunningInTray { get; set; } = true;

    /// <summary>The user's own presets (the built-in ones aren't stored).</summary>
    public List<Preset> Presets { get; set; } = new();

    public HotkeySettings Hotkeys { get; set; } = new();

    /// <summary>Built-in presets first, then the user's.</summary>
    [JsonIgnore]
    public IReadOnlyList<Preset> AllPresets => Preset.BuiltIn.Concat(Presets).ToList();

    public Preset? FindPreset(string id) => AllPresets.FirstOrDefault(p => p.Id == id);

    public AppSettings WithPreset(Preset preset)
    {
        if (preset.IsBuiltIn) return this;
        var list = Presets.ToList();
        int i = list.FindIndex(p => p.Id == preset.Id);
        if (i >= 0) list[i] = preset.Clamped(); else list.Add(preset.Clamped());
        return this with { Presets = list };
    }

    public AppSettings WithoutPreset(string id) => this with { Presets = Presets.Where(p => p.Id != id).ToList() };

    /// <summary>The look used when no game profile matches.</summary>
    [JsonIgnore]
    public Look DefaultLook => new() { FilterEnabled = FilterEnabled, Color = Color, Monitors = Monitors };

    public AppSettings WithDefaultLook(Look look) =>
        this with { FilterEnabled = look.FilterEnabled, Color = look.Color, Monitors = look.Monitors };

    public GameProfile? Profile(string id) => Profiles.FirstOrDefault(p => p.Id == id);

    public AppSettings WithProfile(GameProfile profile)
    {
        var list = Profiles.ToList();
        int i = list.FindIndex(p => p.Id == profile.Id);
        if (i >= 0) list[i] = profile; else list.Add(profile);
        return this with { Profiles = list };
    }

    public AppSettings WithoutProfile(string id) => this with { Profiles = Profiles.Where(p => p.Id != id).ToList() };

    /// <summary>The look for a profile id, or the default look for null.</summary>
    public Look LookFor(string? profileId) =>
        profileId == null ? DefaultLook : Profile(profileId)?.Look ?? DefaultLook;

    public AppSettings WithLook(string? profileId, Look look)
    {
        if (profileId == null) return WithDefaultLook(look);
        var p = Profile(profileId);
        return p == null ? this : WithProfile(p with { Look = look });
    }

    // Kept for callers that only deal with the default look.
    public MonitorSettings For(string deviceName) => DefaultLook.For(deviceName);
    public AppSettings With(string deviceName, MonitorSettings m) => WithDefaultLook(DefaultLook.With(deviceName, m));

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LevitasArc", "settings.json");

    /// <summary>Loads settings; returns defaults if the file is missing or unreadable.</summary>
    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path)) return new AppSettings();
            var loaded = JsonSerializer.Deserialize(File.ReadAllText(path), AppSettingsJson.Default.AppSettings);
            if (loaded == null) return new AppSettings();
            return loaded with
            {
                Color = loaded.Color.Clamped(),
                Profiles = loaded.Profiles.Select(p => p with { Look = p.Look.Clamped() }).ToList(),
                Presets = (loaded.Presets ?? new()).Where(p => !p.IsBuiltIn).Select(p => p.Clamped()).ToList(),
                Hotkeys = loaded.Hotkeys ?? new HotkeySettings(),
            };
        }
        catch (Exception ex)
        {
            LastLoadError = ex.Message;
            return new AppSettings();
        }
    }

    /// <summary>Why the last Load fell back to defaults, if it did.</summary>
    public static string? LastLoadError { get; private set; }

    /// <summary>Writes to a temp file first, so a crash mid-save can't leave a broken settings file.</summary>
    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, AppSettingsJson.Default.AppSettings));
        File.Move(tmp, path, overwrite: true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal partial class AppSettingsJson : JsonSerializerContext { }
