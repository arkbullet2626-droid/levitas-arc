using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace LevitasArc.App.Views;

public sealed partial class ColourPage : Page
{
    // Sliders and toggles fire events while the page is still being built, before saved values are
    // loaded. Ignore everything until LoadFromSettings has run, or defaults would overwrite settings.
    private bool _ready;
    private bool _loading = true;
    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();

    public ColourPage()
    {
        InitializeComponent();
        Loaded += (_, _) => LoadFromSettings();
    }

    private static Services.DisplayEngine Engine => App.Engine;

    private void LoadFromSettings()
    {
        _loading = true;
        var s = Engine.Settings;
        FilterToggle.IsOn = s.FilterEnabled;
        SaturationSlider.Value = s.Color.SaturationPercent;
        BrightnessSlider.Value = s.Color.Brightness;
        ContrastSlider.Value = s.Color.ContrastPercent;
        WarmthSlider.Value = s.Color.Warmth;

        _monitors = Engine.Monitors;
        MonitorBox.ItemsSource = _monitors.Select(m => $"{Monitors.FriendlyName(m)}  ·  {m.AdapterName}").ToList();
        var primary = Engine.PrimaryMonitor;
        MonitorBox.SelectedIndex = primary == null ? -1 : _monitors.ToList().IndexOf(primary);
        _loading = false;

        _ready = true;
        UpdateColourLabels();
        LoadMonitor();
        ShowProblems();
    }

    private MonitorInfo? SelectedMonitor =>
        MonitorBox.SelectedIndex >= 0 && MonitorBox.SelectedIndex < _monitors.Count ? _monitors[MonitorBox.SelectedIndex] : null;

    // ---- Whole screen ----

    private ColorSettings ColourFromSliders() => new()
    {
        SaturationPercent = (int)SaturationSlider.Value,
        Brightness = (int)BrightnessSlider.Value,
        ContrastPercent = (int)ContrastSlider.Value,
        Warmth = (int)WarmthSlider.Value,
    };

    private void ColourSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_ready) return;
        if (_loading) return;
        UpdateColourLabels();
        Engine.SetColor(ColourFromSliders(), FilterToggle.IsOn);
        ShowProblems();
    }

    private void FilterToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        UpdateColourLabels();
        if (_loading) return;
        Engine.SetColor(ColourFromSliders(), FilterToggle.IsOn);
        ShowProblems();
    }

    private void ResetColour_Click(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _loading = true;
        SaturationSlider.Value = 100;
        BrightnessSlider.Value = 0;
        ContrastSlider.Value = 100;
        WarmthSlider.Value = 0;
        _loading = false;
        UpdateColourLabels();
        Engine.SetColor(ColorSettings.Default, FilterToggle.IsOn);
        ShowProblems();
    }

    private void UpdateColourLabels()
    {
        SaturationValue.Text = $"{SaturationSlider.Value:0}%";
        BrightnessValue.Text = Signed(BrightnessSlider.Value);
        ContrastValue.Text = $"{ContrastSlider.Value:0}%";
        WarmthValue.Text = Signed(WarmthSlider.Value);
        FilterSliders.Opacity = FilterToggle.IsOn ? 1.0 : 0.45;
        FilterSliders.IsHitTestVisible = FilterToggle.IsOn;
    }

    private static string Signed(double v) => v > 0 ? $"+{v:0}" : $"{v:0}";

    // ---- Per monitor ----

    private void MonitorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        if (_loading) return;
        LoadMonitor();
    }

    private void LoadMonitor()
    {
        var mon = SelectedMonitor;
        _loading = true;
        if (mon == null)
        {
            VibranceToggle.IsEnabled = GammaToggle.IsEnabled = false;
            _loading = false;
            UpdateMonitorLabels();
            return;
        }

        var saved = Engine.Settings.For(mon.DeviceName);
        var vib = Engine.Vibrance(mon.DeviceName);
        bool hasVibrance = vib != null;

        VibranceToggle.IsEnabled = hasVibrance;
        VibranceNote.Visibility = hasVibrance ? Visibility.Collapsed : Visibility.Visible;
        VibranceToggle.IsOn = hasVibrance && saved.Vibrance != null;
        VibranceSlider.Value = saved.Vibrance ?? vib?.Percent ?? 50;

        GammaToggle.IsEnabled = true;
        GammaToggle.IsOn = saved.Gamma != null;
        GammaSlider.Value = Math.Round((saved.Gamma ?? 1.0) * 100);
        _loading = false;
        UpdateMonitorLabels();
    }

    private void MonitorControl_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        UpdateMonitorLabels();
        if (!_loading) SaveMonitor();
    }

    private void MonitorSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_ready) return;
        UpdateMonitorLabels();
        if (!_loading) SaveMonitor();
    }

    private void SaveMonitor()
    {
        var mon = SelectedMonitor;
        if (mon == null) return;
        Engine.SetMonitor(mon.DeviceName, new MonitorSettings
        {
            Vibrance = VibranceToggle.IsOn ? (int)VibranceSlider.Value : null,
            Gamma = GammaToggle.IsOn ? GammaSlider.Value / 100.0 : null,
        });
        ShowProblems();
    }

    private void UpdateMonitorLabels()
    {
        VibranceValue.Text = $"{VibranceSlider.Value:0}%";
        GammaValue.Text = $"{GammaSlider.Value / 100.0:0.00}";
        VibranceSlider.IsEnabled = VibranceToggle.IsEnabled && VibranceToggle.IsOn;
        GammaSlider.IsEnabled = GammaToggle.IsEnabled && GammaToggle.IsOn;
    }

    private void ShowProblems()
    {
        var problems = Engine.Problems;
        ProblemBar.Message = string.Join("\n", problems);
        ProblemBar.IsOpen = problems.Count > 0;
    }
}
