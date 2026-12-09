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

    /// <summary>The primary monitor, or the first one if Windows marks none as primary.</summary>
    public static MonitorInfo? Primary(IReadOnlyList<MonitorInfo>? monitors = null)
    {
        monitors ??= List();
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();
    }

    /// <summary>A friendly name such as "Monitor 2 (main) - NVIDIA GeForce RTX 5070".</summary>
    public static string FriendlyName(MonitorInfo m)
    {
        string number = new string(m.DeviceName.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        string label = number.Length > 0 ? $"Monitor {number}" : m.DeviceName;
        return $"{label}{(m.IsPrimary ? " (main)" : "")}";
    }
}
