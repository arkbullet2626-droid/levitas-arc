using LevitasArc.Core.Color;
using LevitasArc.Core.Display;

namespace LevitasArc.Core.Tests;

public class ColorMathTests
{
    private const float Tol = 1e-4f;

    [Fact]
    public void DefaultSettings_GiveIdentity()
    {
        Assert.True(ColorSettings.Default.ToMatrix().IsIdentity());
    }

    [Fact]
    public void ZeroSaturation_GivesGrey()
    {
        var (r, g, b) = ColorMatrix.Saturation(0f).Apply(1f, 0f, 0f);
        Assert.Equal(0.2126f, r, Tol);
        Assert.Equal(r, g, Tol);
        Assert.Equal(r, b, Tol);
    }

    [Fact]
    public void Saturation_KeepsGreyUnchanged()
    {
        var (r, g, b) = ColorMatrix.Saturation(2.5f).Apply(0.4f, 0.4f, 0.4f);
        Assert.Equal(0.4f, r, Tol);
        Assert.Equal(0.4f, g, Tol);
        Assert.Equal(0.4f, b, Tol);
    }

    [Fact]
    public void HigherSaturation_PushesColourAwayFromGrey()
    {
        var (r, _, b) = ColorMatrix.Saturation(1.5f).Apply(0.8f, 0.5f, 0.2f);
        Assert.True(r > 0.8f);
        Assert.True(b < 0.2f);
    }

    [Fact]
    public void Contrast_KeepsMidGrey()
    {
        var (r, _, _) = ColorMatrix.Contrast(1.6f).Apply(0.5f, 0.5f, 0.5f);
        Assert.Equal(0.5f, r, Tol);
    }

    [Fact]
    public void Brightness_AddsOffset()
    {
        var (r, g, b) = ColorMatrix.Brightness(0.1f).Apply(0.2f, 0.3f, 0.4f);
        Assert.Equal(0.3f, r, Tol);
        Assert.Equal(0.4f, g, Tol);
        Assert.Equal(0.5f, b, Tol);
    }

    [Fact]
    public void Warmth_RaisesRedAndLowersBlue()
    {
        var (r, g, b) = ColorMatrix.Warmth(1f).Apply(0.5f, 0.5f, 0.5f);
        Assert.True(r > 0.5f);
        Assert.Equal(0.5f, g, Tol);
        Assert.True(b < 0.5f);
    }

    [Fact]
    public void RowMajor_PutsOffsetsInLastRow()
    {
        var a = ColorMatrix.Brightness(0.25f).ToRowMajor();
        Assert.Equal(0.25f, a[20], Tol);
        Assert.Equal(0.25f, a[22], Tol);
        Assert.Equal(1f, a[24], Tol);
    }

    [Fact]
    public void Settings_AreClamped()
    {
        var s = new ColorSettings { SaturationPercent = 999, ContrastPercent = -5 }.Clamped();
        Assert.Equal(300, s.SaturationPercent);
        Assert.Equal(0, s.ContrastPercent);
    }

    [Fact]
    public void IdentityGammaRamp_IsLinear()
    {
        var ramp = GammaRamp.Identity();
        Assert.Equal(768, ramp.Length);
        Assert.Equal(0, ramp[0]);
        Assert.Equal(65535, ramp[255]);
        Assert.Equal(ramp[128], ramp[256 + 128]);
        Assert.InRange(ramp[128], 32800, 33000);
    }

    [Fact]
    public void HigherGamma_BrightensMidTones()
    {
        Assert.True(GammaRamp.Build(1.5)[128] > GammaRamp.Identity()[128]);
    }
}
