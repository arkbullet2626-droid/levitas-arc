using System;
using LevitasArc.Core.Startup;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LevitasArc.App.Views;

public sealed partial class AboutPage : Page
{
    private bool _ready;

    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = $"Levitas Arc {App.Version} by Opifex Studios. MIT licence.";
        TrayToggle.IsOn = App.Engine.Settings.KeepRunningInTray;
        try { StartupToggle.IsOn = StartWithWindows.IsEnabled(App.ExePath); }
        catch { StartupToggle.IsOn = false; }
        _ready = true;
    }

    private void Tray_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        App.Engine.SetKeepRunningInTray(TrayToggle.IsOn);
    }

    private void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        StartupError.Visibility = Visibility.Collapsed;
        try
        {
            if (StartupToggle.IsOn) StartWithWindows.Enable(App.ExePath);
            else StartWithWindows.Disable();
        }
        catch (Exception ex)
        {
            StartupError.Text = "Couldn't change this: " + ex.Message;
            StartupError.Visibility = Visibility.Visible;
            _ready = false;
            StartupToggle.IsOn = !StartupToggle.IsOn;
            _ready = true;
        }
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        App.Engine.ResetEverything();
        ResetDone.Visibility = Visibility.Visible;
    }
}
