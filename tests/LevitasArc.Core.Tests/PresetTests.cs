using LevitasArc.Core.Color;
using LevitasArc.Core.Input;
using LevitasArc.Core.Presets;
using LevitasArc.Core.Settings;

namespace LevitasArc.Core.Tests;

public class PresetTests
{
    private const string Main = @"\\.\DISPLAY2";

    [Fact]
    public void Code_RoundTrips()
    {
        var p = new Preset { Name = "Rust night", Color = new ColorSettings { SaturationPercent = 160, Brightness = -5, ContrastPercent = 110, Warmth = 20 }, Vibrance = 80, Gamma = 1.2 };
        var code = PresetCode.Encode(p);
        Assert.StartsWith("LA1.", code);
        Assert.True(PresetCode.TryDecode("  " + code + "\n", out var back, out var err), err);
        Assert.Equal(p.Name, back!.Name);
        Assert.Equal(p.Color, back.Color);
        Assert.Equal(80, back.Vibrance);
        Assert.Equal(1.2, back.Gamma);
        Assert.NotEqual(p.Id, back.Id); // a pasted preset is a new copy
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("LA1.!!!notbase64")]
    [InlineData("LA1.e30")] // {} is fine actually -> defaults; checked separately
    public void Decode_RejectsJunkWithAMessage(string code)
    {
        if (code == "LA1.e30")
        {
            Assert.True(PresetCode.TryDecode(code, out var d, out _));
            Assert.Equal("Preset", d!.Name);
            return;
        }
        Assert.False(PresetCode.TryDecode(code, out _, out var err));
        Assert.False(string.IsNullOrEmpty(err));
    }

    [Fact]
    public void Decode_ClampsOutOfRangeValues()
    {
        var evil = new Preset { Name = new string('x', 200), Color = new ColorSettings { SaturationPercent = 9999 }, Vibrance = 500, Gamma = 50 };
        // Encode clamps too, so build the code by hand from an unclamped payload.
        var json = "{\"n\":\"" + new string('x', 200) + "\",\"s\":9999,\"v\":500,\"g\":50}";
        var code = "LA1." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.True(PresetCode.TryDecode(code, out var p, out _));
        Assert.Equal(300, p!.Color.SaturationPercent);
        Assert.Equal(100, p.Vibrance);
        Assert.Equal(2.0, p.Gamma);
        Assert.Equal(Preset.MaxNameLength, p.Name.Length);
        Assert.NotNull(evil);
    }

    [Fact]
    public void Over_KeepsMonitorSettingsThePresetDoesntSet()
    {
        var baseLook = new Look().With(Main, new MonitorSettings { Vibrance = 70 });
        var colourOnly = Preset.BuiltIn[0];
        var look = colourOnly.Over(baseLook, Main);
        Assert.Equal(70, look.For(Main).Vibrance);
        Assert.Equal(colourOnly.Color, look.Color);

        var withGamma = new Preset { Gamma = 1.3 };
        var look2 = withGamma.Over(baseLook, Main);
        Assert.Equal(70, look2.For(Main).Vibrance);
        Assert.Equal(1.3, look2.For(Main).Gamma);
    }

    [Fact]
    public void FromLook_TakesMainMonitor()
    {
        var look = new Look { Color = new ColorSettings { Warmth = 10 } }.With(Main, new MonitorSettings { Vibrance = 65 });
        var p = Preset.FromLook("  Mine  ", look, Main);
        Assert.Equal("Mine", p.Name);
        Assert.Equal(65, p.Vibrance);
        Assert.Null(p.Gamma);
        Assert.Equal(10, p.Color.Warmth);
    }

    [Fact]
    public void Settings_SaveAndLoadPresetsAndHotkeys()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var s = new AppSettings().WithPreset(new Preset { Name = "A", Vibrance = 60 })
                with { Hotkeys = new HotkeySettings { Pause = "", NextScene = "Ctrl+Shift+N" } };
            s = s.WithPreset(Preset.BuiltIn[0]); // ignored
            s.Save(path);
            var back = AppSettings.Load(path);
            Assert.Single(back.Presets);
            Assert.Equal(Preset.BuiltIn.Count + 1, back.AllPresets.Count);
            Assert.Equal("", back.Hotkeys.Pause);
            Assert.Equal("Ctrl+Shift+N", back.Hotkeys.NextScene);
            Assert.Equal("Ctrl+Alt+F11", back.Hotkeys.Open);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void OldSettings_GetDefaultHotkeys()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "{\"SchemaVersion\":2,\"Profiles\":[]}");
            var s = AppSettings.Load(path);
            Assert.Equal("Ctrl+Alt+F9", s.Hotkeys.Pause);
            Assert.Empty(s.Presets);
        }
        finally { File.Delete(path); }
    }
}

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+F9", "Ctrl+Alt+F9")]
    [InlineData("alt + ctrl + p", "Ctrl+Alt+P")]
    [InlineData("Shift+Ctrl+7", "Ctrl+Shift+7")]
    [InlineData("Ctrl+NumPad3", "Ctrl+NumPad3")]
    [InlineData("F13", "F13")]
    public void Parse_And_Format(string text, string expected) =>
        Assert.Equal(expected, Hotkey.Parse(text)!.Value.ToString());

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Tab")]
    public void Parse_RejectsBadText(string? text) => Assert.Null(Hotkey.Parse(text));

    [Theory]
    [InlineData("P", false)]
    [InlineData("Shift+P", false)]
    [InlineData("F9", false)]
    [InlineData("F13", true)]
    [InlineData("Shift+F9", true)]
    [InlineData("Ctrl+P", true)]
    public void Problem_BlocksTypingKeys(string text, bool ok) =>
        Assert.Equal(ok, Hotkey.Parse(text)!.Value.Problem() == null);
}
