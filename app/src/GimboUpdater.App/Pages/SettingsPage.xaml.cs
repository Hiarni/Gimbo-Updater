using System.Windows;
using System.Windows.Controls;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);
        foreach (var tab in new[] { TabGeneral, TabUpdates, TabAbout }) tab.Checked += (_, _) => Scroller.ScrollToTop();
    }

    /// <summary>general, updates oder about.</summary>
    public void ShowTab(string tab) => (tab switch
    {
        "updates" => TabUpdates,
        "about" => TabAbout,
        _ => TabGeneral,
    }).IsChecked = true;

    private void OnResetWindow(object sender, RoutedEventArgs e) => (Window.GetWindow(this) as MainWindow)?.ResetPlace();

    private void OnLicenses(object sender, RoutedEventArgs e)
    {
        var show = LicenseText.Visibility != Visibility.Visible;
        if (show && LicenseText.Text.Length == 0) LicenseText.Text = Read("THIRD-PARTY-NOTICES.txt") + "\n\n" + Read("LICENSE.txt");
        LicenseText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        static string Read(string name)
        {
            using var stream = typeof(App).Assembly.GetManifestResourceStream(name);
            return stream is null ? "" : new StreamReader(stream).ReadToEnd();
        }
    }
}
