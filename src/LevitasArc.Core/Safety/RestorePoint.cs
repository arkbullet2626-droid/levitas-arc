using System.Text.Json;
using System.Text.Json.Serialization;
using LevitasArc.Core.Display;

namespace LevitasArc.Core.Safety;

/// <summary>
/// Saves the user's original gamma and vibrance before Levitas Arc changes them, so they can be
/// restored even after a crash (on next start, or with "reset"). The colour filter needs no
/// saving: Windows removes it when the process exits.
/// </summary>
public sealed class RestorePoint
{
    public Dictionary<string, ushort[]> GammaRamps { get; set; } = new();
    public Dictionary<string, int> VibranceLevels { get; set; } = new();

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LevitasArc", "restore.json");

    /// <summary>Records the current state of every monitor, unless a restore point already exists.</summary>
    public static RestorePoint CaptureIfMissing(string? path = null)
    {
        path ??= DefaultPath;
        var existing = Load(path);
        if (existing != null) return existing;

        var rp = new RestorePoint();
        foreach (var m in Monitors.List())
        {
            try { rp.GammaRamps[m.DeviceName] = GammaRamp.Read(m.DeviceName); } catch { /* not readable */ }
            var vib = NvidiaVibrance.IsAvailable ? NvidiaVibrance.Get(m.DeviceName) : null;
            if (vib != null) rp.VibranceLevels[m.DeviceName] = vib.Current;
        }
        rp.Save(path);
        return rp;
    }

    public static RestorePoint? Load(string? path = null)
    {
        path ??= DefaultPath;
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize(File.ReadAllText(path), RestorePointJson.Default.RestorePoint); }
        catch { return null; }
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, RestorePointJson.Default.RestorePoint));
    }

    /// <summary>
    /// Puts gamma and vibrance back and deletes the restore point. Returns lines describing what happened.
    /// With no restore point nothing was changed, so nothing is touched.
    /// </summary>
    public static IReadOnlyList<string> RestoreAndClear(string? path = null)
    {
        path ??= DefaultPath;
        var rp = Load(path);
        if (rp == null) return new[] { "Nothing to restore: no changes were saved." };

        var log = new List<string>();
        foreach (var m in Monitors.List())
            log.AddRange(rp.RestoreMonitor(m.DeviceName, gamma: true, vibrance: true));
        if (File.Exists(path)) File.Delete(path);
        return log;
    }

    /// <summary>Puts one monitor's gamma and/or vibrance back to the saved originals.</summary>
    public IReadOnlyList<string> RestoreMonitor(string deviceName, bool gamma, bool vibrance)
    {
        var log = new List<string>();
        if (gamma)
        {
            ushort[] ramp = GammaRamps.TryGetValue(deviceName, out var saved) ? saved : GammaRamp.Identity();
            log.Add($"{deviceName} gamma: {(GammaRamp.Set(deviceName, ramp) ? "restored" : "FAILED")}");
        }
        if (vibrance && VibranceLevels.TryGetValue(deviceName, out int level) && NvidiaVibrance.IsAvailable)
            log.Add($"{deviceName} vibrance: {(NvidiaVibrance.SetLevel(deviceName, level) ? "restored" : "FAILED")}");
        return log;
    }
}

/// <summary>Source-generated JSON, so the app can be trimmed safely.</summary>
[JsonSerializable(typeof(RestorePoint))]
internal partial class RestorePointJson : JsonSerializerContext { }
