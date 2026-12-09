using System.Reflection;
using LevitasArc.App.Services;
using Microsoft.UI.Xaml;

namespace LevitasArc.App;

public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    /// <summary>Applies and remembers the user's display settings. Created on the UI thread.</summary>
    public static DisplayEngine Engine { get; private set; } = null!;

    public static string Version
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Engine = new DisplayEngine();
        Engine.ApplyAll();

        _window = new MainWindow();
        // Closing the window puts gamma and vibrance back; the colour filter clears with the process.
        _window.Closed += (_, _) => Engine.Dispose();
        _window.Activate();
    }
}
