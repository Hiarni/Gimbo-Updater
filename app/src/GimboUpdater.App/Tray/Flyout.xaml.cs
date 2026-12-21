using System.Windows;
using System.Windows.Media;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>Klick aufs Symbol im Infobereich: Zustand, anstehende Updates, zuletzt installiert.</summary>
public partial class Flyout : TrayPane
{
    private const int MaxRows = 4;

    public Flyout()
    {
        InitializeComponent();
        DataContext = App.Vm;
        OpenButton.Content = IconText("\uE8A7", L.T("Fenster öffnen", "Open window"));
        AllButton.Content = L.T("Alle aktualisieren", "Update all");
        QuitButton.Content = IconText("\uE7E8", L.T("Beenden", "Exit"));
        var ok = (SolidColorBrush)FindResource("OkBrush");
        GoodIcon.Background = new SolidColorBrush(Color.FromArgb(0x30, ok.Color.R, ok.Color.G, ok.Color.B));
        GoodIcon.Child = Glyph("\uE73E", 14, ok);
        App.Vm.SummaryChanged += Refresh;
        Closed += (_, _) => App.Vm.SummaryChanged -= Refresh;
        Refresh();
        Loaded += (_, _) => PlaceBottomRight();
        SizeChanged += (_, _) => PlaceBottomRight(); // Liste ändert sich: unten bleiben
    }

    private void Refresh()
    {
        var vm = App.Vm;
        Dot.Fill = DotBrush();
        var list = vm.Updates.Take(MaxRows).ToList();
        UpdateList.ItemsSource = list;
        UpdateList.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var more = vm.Updates.Count - list.Count;
        MoreUpdates.Visibility = more > 0 ? Visibility.Visible : Visibility.Collapsed;
        MoreUpdates.Content = L.T($"und {more} weitere im Fenster …", $"and {more} more in the window …");
        AllGood.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        // Fußleiste: bei Updates „Alle aktualisieren“, sonst „Beenden“ (wie bei Gimbo Air)
        var many = vm.UpdateCount > 1 && vm.Busy is null;
        AllButton.Visibility = many ? Visibility.Visible : Visibility.Collapsed;
        QuitButton.Visibility = many ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        App.ShowWindow("apps");
    }

    private void OnAll(object sender, RoutedEventArgs e) => App.Vm.UpdateAllCommand.Execute(null);

    private void OnQuit(object sender, RoutedEventArgs e) => App.Quit();
}
