using System.Text.Json;
using System.Text.Json.Serialization;
using LevitasArc.Core.Color;

namespace LevitasArc.Core.Settings;

/// <summary>Settings for one monitor. Null means "leave as Windows has it".</summary>
public sealed record MonitorSettings
{
    /// <summary>NVIDIA vibrance, 0 to 100.</summary>
    public int? Vibrance { get; init; }

    /// <summary>Gamma, 0.5 to 2.0. 1 = normal.</summary>
    public double? Gamma { get; init; }
}

/// <summary>Everything Levitas Arc remembers between runs. Stored as JSON in the user's app data.</summary>
public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Whether the whole-screen colour filter is on.</summary>
    public bool FilterEnabled { get; init; } = true;

    public ColorSettings Color { get; init; } = ColorSettings.Default;

    /// <summary>Keyed by Windows device name, e.g. \\.\DISPLAY2.</summary>
    public Dictionary<string, MonitorSettings> Monitors { get; init; } = new();

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LevitasArc", "settings.json");

    public MonitorSettings For(string deviceName) =>
        Monitors.TryGetValue(deviceName, out var m) ? m : new MonitorSettings();

    public AppSettings With(string deviceName, MonitorSettings m)
    {
        var copy = new Dictionary<string, MonitorSettings>(Monitors) { [deviceName] = m };
        return this with { Monitors = copy };
    }

    /// <summary>Loads settings; returns defaults if the file is missing or unreadable.</summary>
    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path)) return new AppSettings();
            var loaded = JsonSerializer.Deserialize(File.ReadAllText(path), AppSettingsJson.Default.AppSettings);
            return loaded == null ? new AppSettings() : loaded with { Color = loaded.Color.Clamped() };
        }
        catch
        {
            return new AppSettings();
        }
    }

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
