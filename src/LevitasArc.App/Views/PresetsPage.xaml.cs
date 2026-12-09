using LevitasArc.Core.Presets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace LevitasArc.App.Views;

public sealed partial class PresetsPage : Page
{
    private sealed record Target(string? ProfileId, string Label)
    {
        public override string ToString() => Label;
    }

    public PresetsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Render();
            App.Engine.StateChanged += UpdateScene;
        };
        Unloaded += (_, _) => App.Engine.StateChanged -= UpdateScene;
    }

    /// <summary>The default look plus every game's look.</summary>
    private static List<Target> Targets()
    {
        var list = new List<Target> { new(null, "Default look") };
        list.AddRange(App.Engine.Settings.Profiles.Select(p => new Target(p.Id, p.Name)));
        return list;
    }

    private void UpdateScene()
    {
        var scene = App.Engine.ActiveScene;
        string key = App.Engine.Settings.Hotkeys.NextScene;
        SceneText.Text = scene != null ? $"Scene on now: {scene.Name}"
            : string.IsNullOrWhiteSpace(key) ? "No scene on."
            : $"No scene on. Press {key} in a game to step through your presets.";
        SceneOffButton.Visibility = scene != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Render()
    {
        UpdateScene();
        var targets = Targets();
        SourceBox.ItemsSource = targets;
        SourceBox.SelectedIndex = 0;

        PresetList.Children.Clear();
        foreach (var p in App.Engine.Settings.AllPresets) PresetList.Children.Add(Card(p, targets));
    }

    private void SceneOff_Click(object sender, RoutedEventArgs e) => App.Engine.SetScene(null);

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var source = SourceBox.SelectedItem as Target ?? new Target(null, "Default look");
        string name = string.IsNullOrWhiteSpace(NameBox.Text) ? source.Label : NameBox.Text;
        var preset = App.Engine.PresetFromLook(name, source.ProfileId);
        App.Engine.SavePreset(preset);
        NameBox.Text = "";
        Render();
        Say($"Saved \"{preset.Name}\".");
    }

    private void Paste_Click(object sender, RoutedEventArgs e)
    {
        if (!PresetCode.TryDecode(CodeBox.Text, out var preset, out var error))
        {
            Say(error ?? "That code didn't work.");
            return;
        }
        App.Engine.SavePreset(preset!);
        CodeBox.Text = "";
        Render();
        Say($"Added \"{preset!.Name}\": {preset.Summary()}.");
    }

    private void Say(string text)
    {
        Message.Text = text;
        Message.Visibility = Visibility.Visible;
    }

    private UIElement Card(Preset p, List<Target> targets)
    {
        var res = Application.Current.Resources;
        var title = new TextBlock { Text = p.IsBuiltIn ? $"{p.Name} (built in)" : p.Name };
        title.Style = (Style)res["SectionTitleTextStyle"];
        var summary = new TextBlock { Text = p.Summary(), TextWrapping = TextWrapping.Wrap };
        summary.Style = (Style)res["SecondaryTextStyle"];

        var show = new Button { Content = "Show now" };
        show.Style = (Style)res["PrimaryButtonStyle"];
        show.Click += (_, _) => App.Engine.SetScene(p.Id);

        var useFor = new DropDownButton { Content = "Use for" };
        var menu = new MenuFlyout();
        foreach (var t in targets)
        {
            var item = new MenuFlyoutItem { Text = t.Label };
            item.Click += (_, _) =>
            {
                App.Engine.UsePresetFor(t.ProfileId, p);
                Say($"{t.Label} now uses \"{p.Name}\". You can fine-tune it on the Colour page.");
            };
            menu.Items.Add(item);
        }
        useFor.Flyout = menu;

        var copy = new Button { Content = "Copy code" };
        copy.Style = (Style)res["SecondaryButtonStyle"];
        copy.Click += (_, _) =>
        {
            var data = new DataPackage();
            data.SetText(PresetCode.Encode(p));
            Clipboard.SetContent(data);
            Say($"Code for \"{p.Name}\" copied. Paste it anywhere to share it.");
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        buttons.Children.Add(show);
        buttons.Children.Add(useFor);
        buttons.Children.Add(copy);

        if (!p.IsBuiltIn)
        {
            var remove = new Button { Content = "Remove" };
            remove.Style = (Style)res["SecondaryButtonStyle"];
            remove.Click += async (_, _) =>
            {
                var confirm = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = $"Remove {p.Name}?",
                    Content = "Looks you already copied it into stay as they are.",
                    PrimaryButtonText = "Remove",
                    CloseButtonText = "Cancel",
                    DefaultButton = ContentDialogButton.Close,
                };
                if (await confirm.ShowAsync() == ContentDialogResult.Primary)
                {
                    App.Engine.DeletePreset(p.Id);
                    Render();
                }
            };
            buttons.Children.Add(remove);
        }

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(title);
        panel.Children.Add(summary);
        panel.Children.Add(buttons);

        var border = new Border { Child = panel };
        border.Style = (Style)res["CardBorderStyle"];
        return border;
    }
}
