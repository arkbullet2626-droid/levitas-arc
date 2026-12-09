using System;
using LevitasArc.App.Services;
using LevitasArc.Core.Input;
using LevitasArc.Core.Startup;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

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

        foreach (var box in new[] { PauseKeyBox, SceneKeyBox, OpenKeyBox })
        {
            box.PreviewKeyDown += HotkeyBox_PreviewKeyDown;
            box.GotFocus += (_, _) => App.SuspendHotkeys(); // so pressing the old keys here doesn't trigger them
            box.LostFocus += (_, _) => RegisterHotkeys();
        }
        ShowHotkeys();
        Loaded += (_, _) => ShowProblems(App.ApplyHotkeys());
    }

    private void ShowHotkeys()
    {
        var h = App.Engine.Settings.Hotkeys;
        PauseKeyBox.Text = Display(h.Pause);
        SceneKeyBox.Text = Display(h.NextScene);
        OpenKeyBox.Text = Display(h.Open);
    }

    private static string Display(string text) => string.IsNullOrWhiteSpace(text) ? "Off" : text;

    private static bool Down(VirtualKey k) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(CoreVirtualKeyStates.Down);

    private void HotkeyBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not TextBox box) return;
        e.Handled = true;
        var key = e.Key;

        if (key is VirtualKey.Tab) { e.Handled = false; return; } // keep keyboard navigation working
        if (key is VirtualKey.Control or VirtualKey.Menu or VirtualKey.Shift or VirtualKey.LeftWindows or VirtualKey.RightWindows
            or VirtualKey.LeftControl or VirtualKey.RightControl or VirtualKey.LeftMenu or VirtualKey.RightMenu
            or VirtualKey.LeftShift or VirtualKey.RightShift)
            return; // wait for the actual key

        string text;
        if (key is VirtualKey.Back or VirtualKey.Delete) text = "";
        else
        {
            var mods = HotkeyModifiers.None;
            if (Down(VirtualKey.Control)) mods |= HotkeyModifiers.Ctrl;
            if (Down(VirtualKey.Menu)) mods |= HotkeyModifiers.Alt;
            if (Down(VirtualKey.Shift)) mods |= HotkeyModifiers.Shift;
            if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows)) mods |= HotkeyModifiers.Win;
            var hk = new Hotkey(mods, (int)key);
            if (hk.Problem() is { } why)
            {
                ShowMessage(why);
                return;
            }
            text = hk.ToString();
        }

        var h = App.Engine.Settings.Hotkeys;
        if (text.Length > 0 && new[] { h.Pause, h.NextScene, h.Open }.Contains(text) && Current(box) != text)
        {
            ShowMessage($"{text} is already used for another action here.");
            return;
        }
        App.Engine.SetHotkeys((box.Tag as string) switch
        {
            "Pause" => h with { Pause = text },
            "NextScene" => h with { NextScene = text },
            _ => h with { Open = text },
        });
        HotkeyMessage.Visibility = Visibility.Collapsed;
        ShowHotkeys();
    }

    private static string Current(TextBox box)
    {
        var h = App.Engine.Settings.Hotkeys;
        return (box.Tag as string) switch { "Pause" => h.Pause, "NextScene" => h.NextScene, _ => h.Open };
    }

    private void RegisterHotkeys() => ShowProblems(App.ApplyHotkeys());

    private void ShowProblems(IReadOnlyDictionary<HotkeyAction, string> problems)
    {
        if (problems.Count == 0) { HotkeyMessage.Visibility = Visibility.Collapsed; return; }
        ShowMessage(string.Join("\n", problems.Select(p => $"{ActionName(p.Key)}: {p.Value}")));
    }

    private static string ActionName(HotkeyAction a) => a switch
    {
        HotkeyAction.Pause => "Pause",
        HotkeyAction.NextScene => "Next scene",
        _ => "Open",
    };

    private void ShowMessage(string text)
    {
        HotkeyMessage.Text = text;
        HotkeyMessage.Visibility = Visibility.Visible;
    }

    private void DefaultHotkeys_Click(object sender, RoutedEventArgs e)
    {
        App.Engine.SetHotkeys(new HotkeySettings());
        ShowHotkeys();
        RegisterHotkeys();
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
