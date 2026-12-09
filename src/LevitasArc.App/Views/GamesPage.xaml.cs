using System.Diagnostics;
using LevitasArc.Core.Profiles;
using LevitasArc.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LevitasArc.App.Views;

public sealed partial class GamesPage : Page
{
    // Programs that are never games, left out of the pick list.
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "LevitasArc", "ApplicationFrameHost", "SystemSettings", "TextInputHost", "ShellExperienceHost",
        "StartMenuExperienceHost", "SearchHost", "LockApp", "Taskmgr", "devenv", "Code", "WindowsTerminal", "cmd",
        "powershell", "pwsh", "conhost",
    };

    public GamesPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            LoadRunningPrograms();
            Render();
            App.Engine.StateChanged += OnEngineChanged;
        };
        Unloaded += (_, _) => App.Engine.StateChanged -= OnEngineChanged;
    }

    private void OnEngineChanged() => UpdateStatus();

    private void UpdateStatus()
    {
        var p = App.Engine.ActiveProfile;
        StatusText.Text = App.Engine.IsPaused ? "Colours are paused (right-click the tray icon to resume)."
            : p != null ? $"On screen now: {p.Name}" : "On screen now: your default look";
    }

    private void LoadRunningPrograms()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.MainWindowHandle != IntPtr.Zero && !NotGames.Contains(proc.ProcessName))
                    names.Add(proc.ProcessName + ".exe");
            }
            catch { /* some processes can't be read; skip them */ }
            finally { proc.Dispose(); }
        }
        ProgramBox.ItemsSource = names.ToList();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadRunningPrograms();

    private void ProgramBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProgramBox.SelectedItem is string exe && string.IsNullOrWhiteSpace(NameBox.Text))
            NameBox.Text = exe[..^4];
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        string exe = (ProgramBox.SelectedItem as string ?? ProgramBox.Text ?? "").Trim();
        string key = ProfileMatcher.Normalize(exe);
        if (key.Length == 0)
        {
            ShowError("Pick a program from the list or type its name.");
            return;
        }
        if (App.Engine.Settings.Profiles.Any(p => ProfileMatcher.Normalize(p.ExeName) == key))
        {
            ShowError($"{key}.exe already has a profile.");
            return;
        }

        string name = string.IsNullOrWhiteSpace(NameBox.Text) ? key : NameBox.Text.Trim();
        var profile = App.Engine.AddProfile(name, key + ".exe");
        AddError.Visibility = Visibility.Collapsed;
        ProgramBox.SelectedItem = null;
        ProgramBox.Text = "";
        NameBox.Text = "";
        // Straight to its colours, starting from the default look.
        MainWindow.Current?.Go("colour", profile.Id);
    }

    private void ShowError(string text)
    {
        AddError.Text = text;
        AddError.Visibility = Visibility.Visible;
    }

    private void Render()
    {
        UpdateStatus();
        ProfileList.Children.Clear();
        var profiles = App.Engine.Settings.Profiles;
        EmptyText.Visibility = profiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var p in profiles) ProfileList.Children.Add(Card(p));
    }

    private UIElement Card(GameProfile p)
    {
        var title = new TextBlock { Text = p.Name };
        title.Style = (Style)Application.Current.Resources["SectionTitleTextStyle"];
        var exe = new TextBlock { Text = p.ExeName, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] };

        var toggle = new ToggleSwitch { IsOn = p.Enabled, OnContent = "On", OffContent = "Off" };
        AutomationName(toggle, $"{p.Name} profile on or off");
        toggle.Toggled += (_, _) => App.Engine.SaveProfile(App.Engine.Settings.Profile(p.Id)! with { Enabled = toggle.IsOn });

        var edit = new Button { Content = "Edit colours", Style = (Style)Application.Current.Resources["PrimaryButtonStyle"] };
        edit.Click += (_, _) => MainWindow.Current?.Go("colour", p.Id);

        var remove = new Button { Content = "Remove", Style = (Style)Application.Current.Resources["SecondaryButtonStyle"] };
        remove.Click += async (_, _) =>
        {
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Remove {p.Name}?",
                Content = "Its look is deleted. The game itself isn't touched.",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            {
                App.Engine.DeleteProfile(p.Id);
                Render();
            }
        };

        var left = new StackPanel { Spacing = 2 };
        left.Children.Add(title);
        left.Children.Add(exe);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(toggle);
        buttons.Children.Add(edit);
        buttons.Children.Add(remove);

        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(left);
        Grid.SetColumn(buttons, 1);
        grid.Children.Add(buttons);

        return new Border { Style = (Style)Application.Current.Resources["CardBorderStyle"], Child = grid };
    }

    private static void AutomationName(DependencyObject o, string name) =>
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(o, name);
}
