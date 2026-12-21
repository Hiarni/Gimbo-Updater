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
        // schmal: rechte Spalte unter die linke
        SizeChanged += (_, e) => Layout(e.NewSize.Width < 900);
    }

    private bool? _narrow;

    private void Layout(bool narrow)
    {
        if (_narrow == narrow) return;
        _narrow = narrow;
        Grid.SetColumn(Right, narrow ? 0 : 2);
        Grid.SetRow(Right, narrow ? 1 : 0);
        Grid.SetColumnSpan(Left, narrow ? 3 : 1);
        Grid.SetColumnSpan(Right, narrow ? 3 : 1);
        Gap.Width = new GridLength(narrow ? 0 : 20);
        RightCol.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Right.Margin = new Thickness(0, narrow ? 14 : 0, 0, 0);
    }

    private void OnResetWindow(object sender, RoutedEventArgs e) => (Window.GetWindow(this) as MainWindow)?.ResetPlace();

    private void OnAllChanges(object sender, RoutedEventArgs e) =>
        new ChangelogWindow(App.Vm.Changes) { Owner = Window.GetWindow(this) }.ShowDialog();

    private void OnGitHub(object sender, RoutedEventArgs e) => App.OpenUrl(App.Vm.Self.Info.RepoUrl.ToString());
}
