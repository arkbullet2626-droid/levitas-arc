using System.Reflection;
using System.Runtime.InteropServices;
using LevitasArc.App.Services;
using LevitasArc.Core.Startup;
using Microsoft.UI.Xaml;

namespace LevitasArc.App;

public partial class App : Application
{
    private static App? _current;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private bool _quitting;
    private bool _toldAboutTray;

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);

    public App()
    {
        InitializeComponent();
        _current = this;
    }

    /// <summary>Applies and remembers the user's looks. Created on the UI thread.</summary>
    public static DisplayEngine Engine { get; private set; } = null!;

    public static string Version
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>Full path of LevitasArc.exe, for "Start with Windows".</summary>
    public static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LevitasArc.exe");

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Engine = new DisplayEngine();
        Engine.Start();

        _window = new MainWindow();
        _window.AppWindow.Closing += (_, e) =>
        {
            if (_quitting || !Engine.Settings.KeepRunningInTray) return;
            // Keep running in the tray so the colours stay on.
            e.Cancel = true;
            _window.AppWindow.Hide();
            if (!_toldAboutTray)
            {
                _toldAboutTray = true;
                _tray?.ShowNotification("Levitas Arc is still running",
                    "Your colours stay on. Right-click the icon near the clock to open it or quit.");
            }
        };
        _window.Closed += (_, _) => Shutdown();

        _tray = new TrayIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "LevitasArc.ico"), "Levitas Arc");
        _tray.Clicked += ShowMainWindow;
        _tray.MenuItems = () => new List<TrayIcon.MenuItem?>
        {
            new("Open Levitas Arc", ShowMainWindow),
            null,
            new(StatusText(), null, Enabled: false),
            new("Pause colours", () => Engine.SetPaused(!Engine.IsPaused), Checked: Engine.IsPaused),
            null,
            new("Quit", Quit),
        };
        Engine.StateChanged += () => _tray?.SetTooltip($"Levitas Arc: {StatusText()}");
        _tray.SetTooltip($"Levitas Arc: {StatusText()}");

        // Started by Windows at sign-in: stay in the tray.
        bool startHidden = Environment.GetCommandLineArgs().Contains(StartWithWindows.TrayArgument);
        if (!startHidden) _window.Activate();
    }

    private static string StatusText() =>
        Engine.IsPaused ? "paused" :
        Engine.ActiveProfile is { } p ? $"{p.Name} profile" : "default look";

    public void ShowMainWindow()
    {
        if (_window == null) return;
        _window.AppWindow.Show();
        _window.Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
    }

    /// <summary>Another launch of LevitasArc.exe asked us to show ourselves.</summary>
    public static void ShowMainWindowFromAnyThread()
    {
        var app = _current;
        app?._window?.DispatcherQueue.TryEnqueue(app.ShowMainWindow);
    }

    public void Quit()
    {
        _quitting = true;
        Shutdown();
        _window?.Close();
        Exit();
    }

    private void Shutdown()
    {
        _tray?.Dispose();
        _tray = null;
        Engine.Dispose(); // puts gamma and vibrance back
    }
}
