using LevitasArc.Core.Settings;

namespace LevitasArc.Core.Profiles;

public static class ProfileMatcher
{
    /// <summary>"C:\Games\cs2.exe", "cs2.exe" and "CS2" all become "cs2".</summary>
    public static string Normalize(string? exeOrProcessName)
    {
        if (string.IsNullOrWhiteSpace(exeOrProcessName)) return "";
        // Split on both slashes ourselves, so Windows paths work in tests on Linux too.
        string name = exeOrProcessName.Trim().Trim('"').Split('\\', '/').Last();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name.ToLowerInvariant();
    }

    /// <summary>The first enabled profile for this process, or null.</summary>
    public static GameProfile? Find(IEnumerable<GameProfile> profiles, string? processName)
    {
        string key = Normalize(processName);
        if (key.Length == 0) return null;
        return profiles.FirstOrDefault(p => p.Enabled && Normalize(p.ExeName) == key);
    }

    /// <summary>
    /// Which monitor settings must be put back to Windows' values when switching from one look to another:
    /// anything the old look changed that the new look leaves alone.
    /// </summary>
    public static IEnumerable<(string Device, bool Gamma, bool Vibrance)> ToRestore(Look from, Look to)
    {
        foreach (var (device, old) in from.Monitors)
        {
            var next = to.For(device);
            bool gamma = old.Gamma != null && next.Gamma == null;
            bool vibrance = old.Vibrance != null && next.Vibrance == null;
            if (gamma || vibrance) yield return (device, gamma, vibrance);
        }
    }
}
