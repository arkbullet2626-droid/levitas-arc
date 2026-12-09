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
    private HotkeyService? _hotkeys;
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
        _tray.MenuItems = TrayMenu;
        Engine.StateChanged += () => _tray?.SetTooltip($"Levitas Arc: {StatusText()}");
        _tray.SetTooltip($"Levitas Arc: {StatusText()}");

        _hotkeys = new HotkeyService(_tray.Handle);
        _tray.HotkeyPressed += id =>
        {
            switch ((HotkeyAction)id)
            {
                case HotkeyAction.Pause: Engine.SetPaused(!Engine.IsPaused); break;
                case HotkeyAction.NextScene: NextScene(notify: true); break;
                case HotkeyAction.Open: ShowMainWindow(); break;
            }
        };
        ApplyHotkeys();

        // Started by Windows at sign-in: stay in the tray.
        bool startHidden = Environment.GetCommandLineArgs().Contains(StartWithWindows.TrayArgument);
        if (!startHidden) _window.Activate();
    }

    private IReadOnlyList<TrayIcon.MenuItem?> TrayMenu()
    {
        var items = new List<TrayIcon.MenuItem?>
        {
            new TrayIcon.MenuItem("Open Levitas Arc", ShowMainWindow),
            null,
            new TrayIcon.MenuItem(StatusText(), null, Enabled: false),
            new TrayIcon.MenuItem("Pause colours", () => Engine.SetPaused(!Engine.IsPaused), Checked: Engine.IsPaused),
            new TrayIcon.MenuItem("Next scene", () => NextScene(notify: false)),
        };
        if (Engine.ActiveScene is { } scene)
            items.Add(new TrayIcon.MenuItem($"Turn off scene ({scene.Name})", () => Engine.SetScene(null)));
        items.Add(null);
        items.Add(new TrayIcon.MenuItem("Quit", Quit));
        return items;
    }

    private static string StatusText()
    {
        if (Engine.IsPaused) return "paused";
        string look = Engine.ActiveProfile is { } p ? $"{p.Name} profile" : "default look";
        return Engine.ActiveScene is { } s ? $"{s.Name} scene on {look}" : look;
    }

    private void NextScene(bool notify)
    {
        if (Engine.IsPaused) Engine.SetPaused(false);
        var scene = Engine.NextScene();
        if (notify) _tray?.ShowNotification("Levitas Arc", scene == null ? "Scene off" : $"Scene: {scene.Name}");
    }

    /// <summary>Registers the hotkeys saved in settings. Returns what couldn't be registered.</summary>
    public static IReadOnlyDictionary<HotkeyAction, string> ApplyHotkeys()
    {
        var hk = _current?._hotkeys;
        if (hk == null) return new Dictionary<HotkeyAction, string>();
        hk.Apply(Engine.Settings.Hotkeys);
        return hk.Problems;
    }

    /// <summary>While the user is typing a new hotkey, the old ones must not fire.</summary>
    public static void SuspendHotkeys() => _current?._hotkeys?.UnregisterAll();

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
        _hotkeys?.Dispose();
        _hotkeys = null;
        _tray?.Dispose();
        _tray = null;
        Engine.Dispose(); // puts gamma and vibrance back
    }
}
