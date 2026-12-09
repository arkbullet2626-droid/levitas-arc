using LevitasArc.Core.Display;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LevitasArc.App.Views;

public sealed partial class DisplayPage : Page
{
    private const int ConfirmSeconds = 15;

    private bool _ready;
    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();
    private List<DisplayMode> _modes = new();
    private List<(int W, int H)> _sizes = new();
    private List<int> _rates = new();

    public DisplayPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        App.Engine.RefreshMonitors();
        _monitors = App.Engine.Monitors;
        MonitorBox.ItemsSource = _monitors.Select(m => $"{Monitors.FriendlyName(m)}  ·  {m.AdapterName}").ToList();
        var primary = App.Engine.PrimaryMonitor;
        MonitorBox.SelectedIndex = primary == null ? -1 : _monitors.ToList().IndexOf(primary);
        _ready = true;
        LoadModes();
    }

    private MonitorInfo? SelectedMonitor =>
        MonitorBox.SelectedIndex >= 0 && MonitorBox.SelectedIndex < _monitors.Count ? _monitors[MonitorBox.SelectedIndex] : null;

    private void MonitorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) LoadModes();
    }

    private void LoadModes()
    {
        var mon = SelectedMonitor;
        ApplyButton.IsEnabled = mon != null;
        if (mon == null) return;

        var current = Safe(() => DisplayModes.Current(mon.DeviceName));
        CurrentText.Text = current == null ? "Current setting: unknown" : $"Current setting: {current.Width} x {current.Height} at {current.RefreshHz} Hz";

        _modes = Safe(() => DisplayModes.Available(mon.DeviceName).ToList()) ?? new();
        _sizes = _modes.Select(m => (m.Width, m.Height)).Distinct().ToList();
        ResolutionBox.ItemsSource = _sizes.Select(s => $"{s.W} x {s.H}{AspectHint(s.W, s.H)}").ToList();
        int idx = current == null ? 0 : _sizes.IndexOf((current.Width, current.Height));
        ResolutionBox.SelectedIndex = _sizes.Count == 0 ? -1 : Math.Max(idx, 0);
        LoadRates(current?.RefreshHz);
    }

    private void ResolutionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) LoadRates(null);
    }

    private void LoadRates(int? prefer)
    {
        if (ResolutionBox.SelectedIndex < 0 || ResolutionBox.SelectedIndex >= _sizes.Count)
        {
            RefreshBox.ItemsSource = null;
            return;
        }
        var size = _sizes[ResolutionBox.SelectedIndex];
        _rates = _modes.Where(m => m.Width == size.W && m.Height == size.H)
                       .Select(m => m.RefreshHz).Distinct().OrderByDescending(r => r).ToList();
        RefreshBox.ItemsSource = _rates.Select(r => $"{r} Hz").ToList();
        int i = prefer is int p ? _rates.IndexOf(p) : -1;
        RefreshBox.SelectedIndex = _rates.Count == 0 ? -1 : Math.Max(i, 0);
    }

    private static string AspectHint(int w, int h)
    {
        if (w * 3 == h * 4) return "  (4:3)";
        if (w * 4 == h * 5) return "  (5:4)";
        if (w * 9 == h * 16) return "  (16:9)";
        if (w * 10 == h * 16) return "  (16:10)";
        return "";
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var mon = SelectedMonitor;
        if (mon == null || ResolutionBox.SelectedIndex < 0 || RefreshBox.SelectedIndex < 0) return;
        var size = _sizes[ResolutionBox.SelectedIndex];
        int hz = _rates[RefreshBox.SelectedIndex];

        var result = Safe(() => DisplayModes.Apply(mon.DeviceName, size.W, size.H, hz));
        if (result != ModeChangeResult.Ok)
        {
            Show(InfoBarSeverity.Error, "That setting didn't work",
                result == ModeChangeResult.NotSupported ? "This monitor doesn't support that combination." : "Windows refused the change.");
            return;
        }

        bool keep = await ConfirmAsync(size.W, size.H, hz);
        if (keep)
        {
            var saved = Safe(() => DisplayModes.ApplyAndSave(mon.DeviceName, size.W, size.H, hz));
            if (saved == ModeChangeResult.Ok)
                Show(InfoBarSeverity.Success, "Kept", $"{size.W} x {size.H} at {hz} Hz is now your Windows setting for this monitor.");
            else
                Show(InfoBarSeverity.Warning, "Applied for now", "It's on, but Windows didn't save it, so it may change back after a restart.");
        }
        else
        {
            Safe(() => DisplayModes.ResetToSaved(mon.DeviceName));
            Show(InfoBarSeverity.Informational, "Changed back", "Your previous setting is back.");
        }
        LoadModes();
    }

    /// <summary>Asks to keep the new mode, and answers "no" by itself after 15 seconds.</summary>
    private async Task<bool> ConfirmAsync(int w, int h, int hz)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Keep this setting?",
            PrimaryButtonText = "Keep",
            CloseButtonText = "Go back",
            DefaultButton = ContentDialogButton.Close,
        };
        int left = ConfirmSeconds;
        string Text() => $"{w} x {h} at {hz} Hz. Going back in {left} seconds.";
        dialog.Content = Text();

        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) =>
        {
            left--;
            if (left <= 0) { timer.Stop(); dialog.Hide(); }
            else dialog.Content = Text();
        };
        timer.Start();
        var answer = await dialog.ShowAsync();
        timer.Stop();
        return answer == ContentDialogResult.Primary;
    }

    private void Revert_Click(object sender, RoutedEventArgs e)
    {
        var mon = SelectedMonitor;
        if (mon == null) return;
        bool ok = Safe(() => DisplayModes.ResetToSaved(mon.DeviceName));
        Show(ok ? InfoBarSeverity.Informational : InfoBarSeverity.Error,
             ok ? "Back to the Windows setting" : "Couldn't change back",
             ok ? "This monitor is using the resolution saved in Windows Settings." : "Try Settings > System > Display.");
        LoadModes();
    }

    private void Show(InfoBarSeverity severity, string title, string message)
    {
        ResultBar.Severity = severity;
        ResultBar.Title = title;
        ResultBar.Message = message;
        ResultBar.IsOpen = true;
    }

    private static T? Safe<T>(Func<T> f)
    {
        try { return f(); }
        catch { return default; }
    }
}
