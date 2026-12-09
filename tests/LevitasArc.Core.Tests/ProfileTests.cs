using LevitasArc.Core.Color;
using LevitasArc.Core.Profiles;
using LevitasArc.Core.Settings;

namespace LevitasArc.Core.Tests;

public class ProfileTests
{
    private static GameProfile P(string exe, bool enabled = true) => new() { Name = exe, ExeName = exe, Enabled = enabled };

    [Theory]
    [InlineData(@"C:\Games\cs2.exe", "cs2")]
    [InlineData("cs2.exe", "cs2")]
    [InlineData("CS2", "cs2")]
    [InlineData("  \"RustClient.EXE\" ", "rustclient")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_StripsPathAndExe(string? input, string expected) =>
        Assert.Equal(expected, ProfileMatcher.Normalize(input));

    [Fact]
    public void Find_MatchesProcessNameCaseInsensitively()
    {
        var list = new[] { P("RustClient.exe"), P("cs2.exe") };
        Assert.Equal("cs2.exe", ProfileMatcher.Find(list, "CS2")!.ExeName);
        Assert.Null(ProfileMatcher.Find(list, "explorer"));
        Assert.Null(ProfileMatcher.Find(list, null));
    }

    [Fact]
    public void Find_SkipsDisabledProfiles()
    {
        Assert.Null(ProfileMatcher.Find(new[] { P("cs2.exe", enabled: false) }, "cs2"));
    }

    [Fact]
    public void ToRestore_ListsSettingsTheNewLookDropped()
    {
        var game = new Look().With("D1", new MonitorSettings { Gamma = 1.3, Vibrance = 80 })
                             .With("D2", new MonitorSettings { Vibrance = 70 });
        var normal = new Look().With("D2", new MonitorSettings { Vibrance = 60 });

        var restore = ProfileMatcher.ToRestore(game, normal).ToList();
        Assert.Single(restore);
        Assert.Equal(("D1", true, true), restore[0]);
        Assert.Empty(ProfileMatcher.ToRestore(normal, game));
    }

    [Fact]
    public void Look_WithEmptyMonitorRemovesIt()
    {
        var look = new Look().With("D1", new MonitorSettings { Gamma = 1.2 }).With("D1", new MonitorSettings());
        Assert.Empty(look.Monitors);
        Assert.True(look.IsNeutral);
    }

    [Fact]
    public void Settings_ProfilesRoundTripAndOldFilesStillLoad()
    {
        string dir = Path.Combine(Path.GetTempPath(), "levitas-profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // A v0.2 file has no Profiles and no KeepRunningInTray.
            string old = Path.Combine(dir, "old.json");
            File.WriteAllText(old, """{ "SchemaVersion": 1, "FilterEnabled": true, "Color": { "SaturationPercent": 130 }, "Monitors": {} }""");
            var loaded = AppSettings.Load(old);
            Assert.Equal(130, loaded.DefaultLook.Color.SaturationPercent);
            Assert.Empty(loaded.Profiles);
            Assert.True(loaded.KeepRunningInTray);

            var profile = P("cs2.exe") with { Look = new Look { Color = new ColorSettings { SaturationPercent = 180 } } };
            var s = loaded.WithProfile(profile);
            string path = Path.Combine(dir, "new.json");
            s.Save(path);
            var back = AppSettings.Load(path);
            Assert.Equal(180, back.LookFor(profile.Id).Color.SaturationPercent);
            Assert.Equal(130, back.LookFor(null).Color.SaturationPercent);
            Assert.Empty(back.WithoutProfile(profile.Id).Profiles);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
