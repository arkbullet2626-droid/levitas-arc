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

    /// <summary>Puts gamma and vibrance back and deletes the restore point. Returns lines describing what happened.</summary>
    public static IReadOnlyList<string> RestoreAndClear(string? path = null)
    {
        path ??= DefaultPath;
        var log = new List<string>();
        var rp = Load(path);
        foreach (var m in Monitors.List())
        {
            ushort[] ramp = rp != null && rp.GammaRamps.TryGetValue(m.DeviceName, out var saved) ? saved : GammaRamp.Identity();
            log.Add($"{m.DeviceName} gamma: {(GammaRamp.Set(m.DeviceName, ramp) ? "restored" : "FAILED")}");

            if (!NvidiaVibrance.IsAvailable) continue;
            bool ok = rp != null && rp.VibranceLevels.TryGetValue(m.DeviceName, out int level)
                ? NvidiaVibrance.SetLevel(m.DeviceName, level)
                : NvidiaVibrance.ResetToDefault(m.DeviceName);
            log.Add($"{m.DeviceName} vibrance: {(ok ? "restored" : "not changed")}");
        }
        if (File.Exists(path)) File.Delete(path);
        return log;
    }
}

/// <summary>Source-generated JSON, so the app can be trimmed safely.</summary>
[JsonSerializable(typeof(RestorePoint))]
internal partial class RestorePointJson : JsonSerializerContext { }
