using LevitasArc.Core.Color;
using LevitasArc.Core.Settings;

namespace LevitasArc.Core.Presets;

/// <summary>
/// A named look you can switch to while playing (a "scene") or copy into a game profile.
/// Vibrance and gamma apply to the main monitor, so a preset works the same on any PC.
/// Null vibrance or gamma means "keep what the current look has".
/// </summary>
public sealed record Preset
{
    public const int MaxNameLength = 40;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public bool FilterEnabled { get; set; } = true;
    public ColorSettings Color { get; set; } = ColorSettings.Default;

    /// <summary>NVIDIA vibrance for the main monitor, 0 to 100.</summary>
    public int? Vibrance { get; set; }

    /// <summary>Gamma for the main monitor, 0.5 to 2.0.</summary>
    public double? Gamma { get; set; }

    public bool IsBuiltIn => Id.StartsWith("builtin-", StringComparison.Ordinal);

    public Preset Clamped() => this with
    {
        Name = CleanName(Name),
        Color = Color.Clamped(),
        Vibrance = Vibrance is int v ? Math.Clamp(v, 0, 100) : null,
        Gamma = Gamma is double g && double.IsFinite(g) ? Math.Round(Math.Clamp(g, 0.5, 2.0), 2) : null,
    };

    public static string CleanName(string? name)
    {
        var s = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (s.Length > MaxNameLength) s = s[..MaxNameLength].TrimEnd();
        return s.Length == 0 ? "Preset" : s;
    }

    /// <summary>This preset laid over another look: colour replaced, main-monitor vibrance/gamma set if the preset has them.</summary>
    public Look Over(Look baseLook, string? mainDevice)
    {
        var look = baseLook with { FilterEnabled = FilterEnabled, Color = Color.Clamped() };
        if (mainDevice != null && (Vibrance != null || Gamma != null))
        {
            var m = baseLook.For(mainDevice);
            look = look.With(mainDevice, m with { Vibrance = Vibrance ?? m.Vibrance, Gamma = Gamma ?? m.Gamma });
        }
        return look;
    }

    /// <summary>Makes a preset from a look, taking vibrance and gamma from the main monitor.</summary>
    public static Preset FromLook(string name, Look look, string? mainDevice)
    {
        var m = mainDevice == null ? new MonitorSettings() : look.For(mainDevice);
        return new Preset
        {
            Name = CleanName(name),
            FilterEnabled = look.FilterEnabled,
            Color = look.Color.Clamped(),
            Vibrance = m.Vibrance,
            Gamma = m.Gamma,
        };
    }

    /// <summary>A short plain description, e.g. "Saturation 140%, contrast 105%".</summary>
    public string Summary()
    {
        var parts = new List<string>();
        var c = Color.Clamped();
        if (!FilterEnabled) parts.Add("Colour filter off");
        else
        {
            if (c.SaturationPercent != 100) parts.Add(c.SaturationPercent == 0 ? "Black and white" : $"Saturation {c.SaturationPercent}%");
            if (c.Brightness != 0) parts.Add($"Brightness {c.Brightness:+0;-0}");
            if (c.ContrastPercent != 100) parts.Add($"Contrast {c.ContrastPercent}%");
            if (c.Warmth != 0) parts.Add(c.Warmth > 0 ? $"Warmer {c.Warmth}" : $"Cooler {-c.Warmth}");
        }
        if (Vibrance is int v) parts.Add($"Vibrance {v}");
        if (Gamma is double g) parts.Add($"Gamma {g:0.00}");
        return parts.Count == 0 ? "No change" : string.Join(", ", parts);
    }

    /// <summary>Presets that ship with Levitas Arc. Colour only, so they never touch your vibrance.</summary>
    public static IReadOnlyList<Preset> BuiltIn { get; } = new[]
    {
        new Preset { Id = "builtin-vivid", Name = "Vivid", Color = new ColorSettings { SaturationPercent = 140, ContrastPercent = 105 } },
        new Preset { Id = "builtin-crisp", Name = "Crisp", Color = new ColorSettings { SaturationPercent = 115, ContrastPercent = 115 } },
        new Preset { Id = "builtin-warm", Name = "Warm evening", Color = new ColorSettings { Warmth = 40, Brightness = -10 } },
        new Preset { Id = "builtin-cool", Name = "Cool", Color = new ColorSettings { Warmth = -30 } },
        new Preset { Id = "builtin-mono", Name = "Black and white", Color = new ColorSettings { SaturationPercent = 0 } },
    };
}
