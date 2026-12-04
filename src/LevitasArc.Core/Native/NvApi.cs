using System.Runtime.InteropServices;

namespace LevitasArc.Core.Native;

/// <summary>
/// Minimal NVAPI binding for digital vibrance. nvapi64.dll ships with the NVIDIA driver and
/// exposes one export, nvapi_QueryInterface, which returns function pointers by ID.
/// The IDs below are listed in nvapi_interface.h in NVIDIA's public NVAPI SDK
/// (https://github.com/NVIDIA/nvapi).
/// </summary>
internal static class NvApi
{
    internal const int NVAPI_OK = 0;
    internal const int NVAPI_END_ENUMERATION = -7;

    private const uint ID_Initialize = 0x0150E828;
    private const uint ID_EnumNvidiaDisplayHandle = 0x9ABDD40D;
    private const uint ID_GetAssociatedNvidiaDisplayHandle = 0x35C29134;
    private const uint ID_GetDVCInfo = 0x4085DE45;
    private const uint ID_SetDVCLevel = 0x172409B4;
    private const uint ID_GetDVCInfoEx = 0x0E45002D;
    private const uint ID_SetDVCLevelEx = 0x4A82C2B1;

    [StructLayout(LayoutKind.Sequential)]
    internal struct DVC_INFO
    {
        public uint version;
        public int currentLevel;
        public int minLevel;
        public int maxLevel;
        public static DVC_INFO Create() => new() { version = (uint)Marshal.SizeOf<DVC_INFO>() | (1u << 16) };
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DVC_INFO_EX
    {
        public uint version;
        public int currentLevel;
        public int minLevel;
        public int maxLevel;
        public int defaultLevel;
        public static DVC_INFO_EX Create() => new() { version = (uint)Marshal.SizeOf<DVC_INFO_EX>() | (1u << 16) };
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr QueryInterfaceFn(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int InitializeFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int EnumNvidiaDisplayHandleFn(uint index, out IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] internal delegate int GetAssociatedNvidiaDisplayHandleFn(string displayName, out IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int GetDVCInfoFn(IntPtr handle, uint outputId, ref DVC_INFO info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int SetDVCLevelFn(IntPtr handle, uint outputId, int level);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int GetDVCInfoExFn(IntPtr handle, uint outputId, ref DVC_INFO_EX info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int SetDVCLevelExFn(IntPtr handle, uint outputId, ref DVC_INFO_EX info);

    internal static InitializeFn? Initialize;
    internal static EnumNvidiaDisplayHandleFn? EnumNvidiaDisplayHandle;
    internal static GetAssociatedNvidiaDisplayHandleFn? GetAssociatedNvidiaDisplayHandle;
    internal static GetDVCInfoFn? GetDVCInfo;
    internal static SetDVCLevelFn? SetDVCLevel;
    internal static GetDVCInfoExFn? GetDVCInfoEx;
    internal static SetDVCLevelExFn? SetDVCLevelEx;

    private static bool _loaded;
    private static bool _available;

    /// <summary>Loads nvapi64.dll and initialises NVAPI. Returns false on machines without an NVIDIA driver.</summary>
    internal static bool TryLoad()
    {
        if (_loaded) return _available;
        _loaded = true;

        string dll = Environment.Is64BitProcess ? "nvapi64.dll" : "nvapi.dll";
        if (!NativeLibrary.TryLoad(dll, out IntPtr lib)) return false;
        if (!NativeLibrary.TryGetExport(lib, "nvapi_QueryInterface", out IntPtr qiPtr)) return false;
        var qi = Marshal.GetDelegateForFunctionPointer<QueryInterfaceFn>(qiPtr);

        T? Get<T>(uint id) where T : Delegate
        {
            IntPtr p = qi(id);
            return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(p);
        }

        Initialize = Get<InitializeFn>(ID_Initialize);
        EnumNvidiaDisplayHandle = Get<EnumNvidiaDisplayHandleFn>(ID_EnumNvidiaDisplayHandle);
        GetAssociatedNvidiaDisplayHandle = Get<GetAssociatedNvidiaDisplayHandleFn>(ID_GetAssociatedNvidiaDisplayHandle);
        GetDVCInfo = Get<GetDVCInfoFn>(ID_GetDVCInfo);
        SetDVCLevel = Get<SetDVCLevelFn>(ID_SetDVCLevel);
        GetDVCInfoEx = Get<GetDVCInfoExFn>(ID_GetDVCInfoEx);
        SetDVCLevelEx = Get<SetDVCLevelExFn>(ID_SetDVCLevelEx);

        _available = Initialize != null && Initialize() == NVAPI_OK;
        return _available;
    }
}
