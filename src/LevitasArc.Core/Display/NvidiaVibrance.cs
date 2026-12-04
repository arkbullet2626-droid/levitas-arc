using LevitasArc.Core.Native;

namespace LevitasArc.Core.Display;

/// <summary>Vibrance range and value for one NVIDIA display, as the driver reports them.</summary>
public sealed record VibranceInfo(string DisplayName, int Current, int Min, int Max, int Default, bool UsesExApi)
{
    /// <summary>Current value as 0..100 percent of the driver's range.</summary>
    public int Percent => Max == Min ? 0 : (int)Math.Round((Current - Min) * 100.0 / (Max - Min));
}

/// <summary>
/// NVIDIA Digital Vibrance, the same setting as the NVIDIA Control Panel slider.
/// The setting stays after this process exits, so save the original and restore it.
/// </summary>
public static class NvidiaVibrance
{
    public static bool IsAvailable => NvApi.TryLoad();

    /// <param name="displayName">A monitor name such as \\.\DISPLAY1.</param>
    public static VibranceInfo? Get(string displayName)
    {
        if (!TryHandle(displayName, out IntPtr handle)) return null;

        if (NvApi.GetDVCInfoEx != null)
        {
            var ex = NvApi.DVC_INFO_EX.Create();
            if (NvApi.GetDVCInfoEx(handle, 0, ref ex) == NvApi.NVAPI_OK)
                return new VibranceInfo(displayName, ex.currentLevel, ex.minLevel, ex.maxLevel, ex.defaultLevel, true);
        }
        if (NvApi.GetDVCInfo != null)
        {
            var info = NvApi.DVC_INFO.Create();
            if (NvApi.GetDVCInfo(handle, 0, ref info) == NvApi.NVAPI_OK)
                return new VibranceInfo(displayName, info.currentLevel, info.minLevel, info.maxLevel, info.minLevel, false);
        }
        return null;
    }

    /// <summary>Sets vibrance as 0..100 percent of the driver's range.</summary>
    public static bool SetPercent(string displayName, int percent)
    {
        var info = Get(displayName);
        if (info == null) return false;
        int level = info.Min + (int)Math.Round(Math.Clamp(percent, 0, 100) / 100.0 * (info.Max - info.Min));
        return SetLevel(displayName, level);
    }

    /// <summary>Sets the raw driver level.</summary>
    public static bool SetLevel(string displayName, int level)
    {
        var info = Get(displayName);
        if (info == null || !TryHandle(displayName, out IntPtr handle)) return false;
        level = Math.Clamp(level, info.Min, info.Max);

        if (info.UsesExApi && NvApi.SetDVCLevelEx != null)
        {
            var ex = NvApi.DVC_INFO_EX.Create();
            ex.currentLevel = level;
            ex.minLevel = info.Min;
            ex.maxLevel = info.Max;
            ex.defaultLevel = info.Default;
            return NvApi.SetDVCLevelEx(handle, 0, ref ex) == NvApi.NVAPI_OK;
        }
        return NvApi.SetDVCLevel != null && NvApi.SetDVCLevel(handle, 0, level) == NvApi.NVAPI_OK;
    }

    public static bool ResetToDefault(string displayName)
    {
        var info = Get(displayName);
        return info != null && SetLevel(displayName, info.Default);
    }

    private static bool TryHandle(string displayName, out IntPtr handle)
    {
        handle = IntPtr.Zero;
        if (!NvApi.TryLoad() || NvApi.GetAssociatedNvidiaDisplayHandle == null) return false;
        return NvApi.GetAssociatedNvidiaDisplayHandle(displayName, out handle) == NvApi.NVAPI_OK && handle != IntPtr.Zero;
    }
}
