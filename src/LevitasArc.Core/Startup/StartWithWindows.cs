using Microsoft.Win32;

namespace LevitasArc.Core.Startup;

/// <summary>Starts Levitas Arc in the notification area when the user signs in (current user only, no admin).</summary>
public static class StartWithWindows
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LevitasArc";
    public const string TrayArgument = "--tray";

    public static string CommandFor(string exePath) => $"\"{exePath}\" {TrayArgument}";

    public static bool IsEnabled(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string v && v.Equals(CommandFor(exePath), StringComparison.OrdinalIgnoreCase);
    }

    public static void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(ValueName, CommandFor(exePath));
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
