using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Settings;

namespace LevitasArc.Core.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "levitas-tests-" + Guid.NewGuid().ToString("N"));
    private string PathIn(string name) => Path.Combine(_dir, name);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var s = AppSettings.Load(PathIn("none.json"));
        Assert.True(s.FilterEnabled);
        Assert.Equal(ColorSettings.Default, s.Color);
        Assert.Empty(s.Monitors);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var s = new AppSettings
        {
            FilterEnabled = false,
            Color = new ColorSettings { SaturationPercent = 140, Warmth = -20 },
        }.With(@"\\.\DISPLAY2", new MonitorSettings { Vibrance = 70, Gamma = 1.2 });

        string path = PathIn("settings.json");
        s.Save(path);
        var loaded = AppSettings.Load(path);

        Assert.False(loaded.FilterEnabled);
        Assert.Equal(140, loaded.Color.SaturationPercent);
        Assert.Equal(-20, loaded.Color.Warmth);
        Assert.Equal(70, loaded.For(@"\\.\DISPLAY2").Vibrance);
        Assert.Equal(1.2, loaded.For(@"\\.\DISPLAY2").Gamma);
        Assert.Null(loaded.For(@"\\.\DISPLAY9").Vibrance);
    }

    [Fact]
    public void CorruptFile_GivesDefaults()
    {
        Directory.CreateDirectory(_dir);
        string path = PathIn("bad.json");
        File.WriteAllText(path, "{ not json");
        Assert.Equal(100, AppSettings.Load(path).Color.SaturationPercent);
    }

    [Fact]
    public void OutOfRangeValues_AreClampedOnLoad()
    {
        Directory.CreateDirectory(_dir);
        string path = PathIn("wild.json");
        File.WriteAllText(path, """{ "Color": { "SaturationPercent": 5000 } }""");
        var loaded = AppSettings.Load(path);
        Assert.True(AppSettings.LastLoadError == null, AppSettings.LastLoadError);
        Assert.Equal(300, loaded.Color.SaturationPercent);
    }

    [Fact]
    public void Primary_PrefersPrimaryFlag()
    {
        var list = new[]
        {
            new MonitorInfo(@"\\.\DISPLAY1", "GPU", false),
            new MonitorInfo(@"\\.\DISPLAY2", "GPU", true),
        };
        Assert.Equal(@"\\.\DISPLAY2", Monitors.Primary(list)!.DeviceName);
        Assert.Equal(@"\\.\DISPLAY1", Monitors.Primary(new[] { list[0] })!.DeviceName);
        Assert.Null(Monitors.Primary(Array.Empty<MonitorInfo>()));
    }

    [Fact]
    public void FriendlyName_UsesNumberAndMain()
    {
        Assert.Equal("Monitor 2 (main)", Monitors.FriendlyName(new MonitorInfo(@"\\.\DISPLAY2", "GPU", true)));
        Assert.Equal("Monitor 13", Monitors.FriendlyName(new MonitorInfo(@"\\.\DISPLAY13", "GPU", false)));
    }
}
