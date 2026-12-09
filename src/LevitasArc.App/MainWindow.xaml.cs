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
    public MainWindow()
    {
        InitializeComponent();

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

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NavList.SelectedItem is not ListViewItem item) return;
        Type page = (item.Tag as string) switch
        {
            "display" => typeof(DisplayPage),
            "about" => typeof(AboutPage),
            _ => typeof(ColourPage),
        };
        if (ContentFrame.CurrentSourcePageType != page) ContentFrame.Navigate(page);
    }
}
