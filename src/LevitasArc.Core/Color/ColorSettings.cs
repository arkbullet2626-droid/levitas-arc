namespace LevitasArc.Core.Color;

/// <summary>
/// The user-facing colour settings. Percent values match the sliders in the app.
/// </summary>
public sealed record ColorSettings
{
    /// <summary>0 to 300. 100 = no change.</summary>
    public int SaturationPercent { get; init; } = 100;

    /// <summary>-100 to 100. 0 = no change.</summary>
    public int Brightness { get; init; }

    /// <summary>0 to 200. 100 = no change.</summary>
    public int ContrastPercent { get; init; } = 100;

    /// <summary>-100 (cool) to 100 (warm). 0 = no change.</summary>
    public int Warmth { get; init; }

    public static ColorSettings Default { get; } = new();

    public ColorSettings Clamped() => this with
    {
        SaturationPercent = Math.Clamp(SaturationPercent, 0, 300),
        Brightness = Math.Clamp(Brightness, -100, 100),
        ContrastPercent = Math.Clamp(ContrastPercent, 0, 200),
        Warmth = Math.Clamp(Warmth, -100, 100),
    };

    /// <summary>Builds the combined matrix: saturation, then warmth, then contrast, then brightness.</summary>
    public ColorMatrix ToMatrix()
    {
        var s = Clamped();
        return ColorMatrix.Saturation(s.SaturationPercent / 100f)
             * ColorMatrix.Warmth(s.Warmth / 100f)
             * ColorMatrix.Contrast(s.ContrastPercent / 100f)
             * ColorMatrix.Brightness(s.Brightness / 100f * 0.5f);
    }
}
