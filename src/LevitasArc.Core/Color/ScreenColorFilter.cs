using System.ComponentModel;
using System.Runtime.InteropServices;
using LevitasArc.Core.Native;

namespace LevitasArc.Core.Color;

/// <summary>
/// Full-screen colour filter using the Windows Magnification API.
/// Windows removes the filter when this process exits, so a crash cannot leave the screen tinted.
/// Must be used from one thread (the API is per thread).
/// </summary>
public sealed class ScreenColorFilter : IDisposable
{
    private bool _initialized;

    public void Apply(ColorSettings settings) => Apply(settings.ToMatrix());

    public void Apply(ColorMatrix matrix)
    {
        EnsureInitialized();
        var effect = new Magnification.MAGCOLOREFFECT { transform = matrix.ToRowMajor() };
        if (!Magnification.MagSetFullscreenColorEffect(ref effect))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "MagSetFullscreenColorEffect failed");
    }

    public void Reset()
    {
        if (!_initialized) return;
        Apply(ColorMatrix.Identity());
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        if (!Magnification.MagInitialize())
            throw new Win32Exception(Marshal.GetLastWin32Error(), "MagInitialize failed");
        _initialized = true;
    }

    public void Dispose()
    {
        if (!_initialized) return;
        try { Reset(); } catch { /* best effort */ }
        Magnification.MagUninitialize();
        _initialized = false;
    }
}
