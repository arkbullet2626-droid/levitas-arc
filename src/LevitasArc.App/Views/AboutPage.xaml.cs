using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LevitasArc.App.Views;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = $"Levitas Arc {App.Version} by Opifex Studios. MIT licence.";
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        App.Engine.ResetEverything();
        ResetDone.Visibility = Visibility.Visible;
    }
}
