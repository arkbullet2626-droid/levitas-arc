using System.ComponentModel;
using System.Runtime.InteropServices;
using LevitasArc.Core.Native;

namespace LevitasArc.Core.Display;

/// <summary>
/// Per-monitor gamma ramps. Unlike the colour filter, a gamma ramp stays after this
/// process exits, so callers must save the original with <see cref="Read"/> and restore it.
/// Windows refuses ramps that stray too far from normal; <see cref="Set"/> reports that as false.
/// </summary>
public static class GammaRamp
{
    private const int Size = 256;

    /// <summary>gamma: 1 = normal, above 1 = brighter mid-tones. brightness: -0.5 to 0.5 offset.</summary>
    public static ushort[] Build(double gamma, double brightness = 0)
    {
        gamma = Math.Clamp(gamma, 0.3, 2.8);
        var ramp = new ushort[Size * 3];
        for (int i = 0; i < Size; i++)
        {
            double v = Math.Pow(i / 255.0, 1.0 / gamma) + brightness;
            ushort value = (ushort)Math.Round(Math.Clamp(v, 0, 1) * 65535);
            ramp[i] = ramp[Size + i] = ramp[2 * Size + i] = value;
        }
        return ramp;
    }

    public static ushort[] Identity() => Build(1.0);

    public static ushort[] Read(string monitorDeviceName)
    {
        var ramp = new ushort[Size * 3];
        WithDc(monitorDeviceName, hdc =>
        {
            if (!Gdi.GetDeviceGammaRamp(hdc, ramp))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "GetDeviceGammaRamp failed");
        });
        return ramp;
    }

    /// <returns>false when Windows rejects the ramp (usually because it is too extreme).</returns>
    public static bool Set(string monitorDeviceName, ushort[] ramp)
    {
        if (ramp.Length != Size * 3) throw new ArgumentException("Ramp must have 768 entries.", nameof(ramp));
        bool ok = false;
        WithDc(monitorDeviceName, hdc => ok = Gdi.SetDeviceGammaRamp(hdc, ramp));
        return ok;
    }

    private static void WithDc(string device, Action<IntPtr> action)
    {
        IntPtr hdc = Gdi.CreateDC(null, device, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) throw new InvalidOperationException($"Could not open {device}.");
        try { action(hdc); }
        finally { Gdi.DeleteDC(hdc); }
    }
}
