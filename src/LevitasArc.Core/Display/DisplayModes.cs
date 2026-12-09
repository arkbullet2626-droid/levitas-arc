using LevitasArc.Core.Native;

namespace LevitasArc.Core.Display;

public sealed record DisplayMode(int Width, int Height, int RefreshHz, int BitsPerPixel)
{
    public override string ToString() => $"{Width}x{Height} @ {RefreshHz} Hz";
}

// Failed first, so a default value never reads as success.
public enum ModeChangeResult { Failed, Ok, NotSupported }

/// <summary>Resolution and refresh rate. Changes are temporary until <see cref="ResetToSaved"/> or a reboot.</summary>
public static class DisplayModes
{
    public static DisplayMode? Current(string monitorDeviceName)
    {
        var dm = Gdi.DEVMODE.Create();
        return Gdi.EnumDisplaySettings(monitorDeviceName, Gdi.ENUM_CURRENT_SETTINGS, ref dm) ? ToMode(dm) : null;
    }

    public static IReadOnlyList<DisplayMode> Available(string monitorDeviceName)
    {
        var set = new HashSet<DisplayMode>();
        for (int i = 0; ; i++)
        {
            var dm = Gdi.DEVMODE.Create();
            if (!Gdi.EnumDisplaySettings(monitorDeviceName, i, ref dm)) break;
            if (dm.dmBitsPerPel >= 32) set.Add(ToMode(dm));
        }
        return set.OrderByDescending(m => m.Width).ThenByDescending(m => m.Height)
                  .ThenByDescending(m => m.RefreshHz).ToList();
    }

    /// <summary>Tests the mode first, then applies it temporarily (not saved to the registry).</summary>
    public static ModeChangeResult Apply(string monitorDeviceName, int width, int height, int refreshHz)
        => Change(monitorDeviceName, width, height, refreshHz, Gdi.CDS_FULLSCREEN);

    /// <summary>Tests the mode first, then applies it and saves it as the Windows setting, so it survives a restart.</summary>
    public static ModeChangeResult ApplyAndSave(string monitorDeviceName, int width, int height, int refreshHz)
        => Change(monitorDeviceName, width, height, refreshHz, Gdi.CDS_UPDATEREGISTRY);

    private static ModeChangeResult Change(string monitorDeviceName, int width, int height, int refreshHz, uint flags)
    {
        var dm = Gdi.DEVMODE.Create();
        if (!Gdi.EnumDisplaySettings(monitorDeviceName, Gdi.ENUM_CURRENT_SETTINGS, ref dm)) return ModeChangeResult.Failed;
        dm.dmPelsWidth = width;
        dm.dmPelsHeight = height;
        dm.dmDisplayFrequency = refreshHz;
        dm.dmFields = Gdi.DM_PELSWIDTH | Gdi.DM_PELSHEIGHT | Gdi.DM_DISPLAYFREQUENCY;

        if (Gdi.ChangeDisplaySettingsEx(monitorDeviceName, ref dm, IntPtr.Zero, Gdi.CDS_TEST, IntPtr.Zero) != Gdi.DISP_CHANGE_SUCCESSFUL)
            return ModeChangeResult.NotSupported;
        return Gdi.ChangeDisplaySettingsEx(monitorDeviceName, ref dm, IntPtr.Zero, flags, IntPtr.Zero) == Gdi.DISP_CHANGE_SUCCESSFUL
            ? ModeChangeResult.Ok : ModeChangeResult.Failed;
    }

    /// <summary>Goes back to the mode saved in Windows settings.</summary>
    public static bool ResetToSaved(string monitorDeviceName) =>
        Gdi.ChangeDisplaySettingsExReset(monitorDeviceName, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == Gdi.DISP_CHANGE_SUCCESSFUL;

    private static DisplayMode ToMode(Gdi.DEVMODE dm) => new(dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency, dm.dmBitsPerPel);
}
