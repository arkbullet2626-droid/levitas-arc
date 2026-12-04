using System.Runtime.InteropServices;
using LevitasArc.Core.Native;

namespace LevitasArc.Core.Display;

public sealed record MonitorInfo(string DeviceName, string AdapterName, bool IsPrimary);

public static class Monitors
{
    /// <summary>Lists display outputs that are part of the desktop, e.g. \\.\DISPLAY1.</summary>
    public static IReadOnlyList<MonitorInfo> List()
    {
        var result = new List<MonitorInfo>();
        for (uint i = 0; ; i++)
        {
            var dd = new Gdi.DISPLAY_DEVICE { cb = Marshal.SizeOf<Gdi.DISPLAY_DEVICE>() };
            if (!Gdi.EnumDisplayDevices(null, i, ref dd, 0)) break;
            if ((dd.StateFlags & Gdi.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;
            result.Add(new MonitorInfo(dd.DeviceName, dd.DeviceString,
                (dd.StateFlags & Gdi.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0));
        }
        return result;
    }
}
