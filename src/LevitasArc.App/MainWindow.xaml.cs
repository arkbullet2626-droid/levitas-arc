using LevitasArc.App.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Windows.UI;

namespace LevitasArc.App;

public sealed partial class MainWindow : Window
{
    private object? _pendingParameter;

    public static MainWindow? Current { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Current = this;

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        var tb = AppWindow.TitleBar;
        tb.PreferredHeightOption = TitleBarHeightOption.Tall;
        tb.ButtonBackgroundColor = Colors.Transparent;
        tb.ButtonInactiveBackgroundColor = Colors.Transparent;
        tb.ButtonForegroundColor = Color.FromArgb(0xFF, 0xF2, 0xEB, 0xDD);
        tb.ButtonInactiveForegroundColor = Color.FromArgb(0xFF, 0xA3, 0x96, 0x7E);
        tb.ButtonHoverBackgroundColor = Color.FromArgb(0xFF, 0x2E, 0x26, 0x17);

        AppWindow.SetIcon("Assets/LevitasArc.ico");
        AppWindow.Resize(new SizeInt32(1040, 760));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = 820;
            p.PreferredMinimumHeight = 600;
        }

        VersionText.Text = $"Version {App.Version}";
        NavList.SelectedIndex = 0;
    }

    /// <summary>Opens a section, e.g. Go("colour", profileId) from the Games page.</summary>
    public void Go(string tag, object? parameter = null)
    {
        _pendingParameter = parameter;
        var item = NavList.Items.OfType<ListViewItem>().FirstOrDefault(i => (i.Tag as string) == tag);
        if (item == null) return;
        if (NavList.SelectedItem == item) Navigate(tag, force: true);
        else NavList.SelectedItem = item;
    }

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NavList.SelectedItem is ListViewItem item) Navigate(item.Tag as string, force: false);
    }

    private void Navigate(string? tag, bool force)
    {
        Type page = tag switch
        {
            "games" => typeof(GamesPage),
            "presets" => typeof(PresetsPage),
            "display" => typeof(DisplayPage),
            "settings" => typeof(AboutPage),
            _ => typeof(ColourPage),
        };
        object? parameter = _pendingParameter;
        _pendingParameter = null;
        if (force || ContentFrame.CurrentSourcePageType != page) ContentFrame.Navigate(page, parameter);
    }
}
