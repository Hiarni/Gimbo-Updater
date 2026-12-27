using System.Windows;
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
        App.Vm.SummaryChanged += Refresh;
        Closed += (_, _) => App.Vm.SummaryChanged -= Refresh;
        Refresh();
        Loaded += (_, _) => PlaceBottomRight();
        SizeChanged += (_, _) => PlaceBottomRight(); // Liste ändert sich: unten bleiben
    }

    private void Refresh()
    {
        var vm = App.Vm;
        StateText.Text = vm.Busy is not null ? L.T("Arbeitet", "Working")
            : vm.IsChecking ? L.T("Sucht", "Checking")
            : vm.UpdateCount > 0 ? L.T(vm.UpdateCount == 1 ? "1 Update" : $"{vm.UpdateCount} Updates", vm.UpdateCount == 1 ? "1 update" : $"{vm.UpdateCount} updates")
            : vm.CheckError is { Length: > 0 } ? L.T("Nicht erreichbar", "Not reachable")
            : vm.Headline;
        // nur bei echter Änderung neu setzen: sonst baut die Liste beim Laden mit jedem Fortschritt ihre Zeilen neu
        var list = vm.Updates.Take(MaxRows).ToList();
        if (UpdateList.ItemsSource is not List<ViewModels.AppItem> old || !old.SequenceEqual(list)) UpdateList.ItemsSource = list;
        UpdatePart.Visibility = Vis(list.Count > 0);
        GoodPart.Visibility = Vis(list.Count == 0);
        GoodText.Text = vm.CurrentCount == 1 ? L.T("App installiert und aktuell", "app installed and up to date") : L.T("Apps installiert und aktuell", "apps installed and up to date");
        GoodSub.Text = vm.CheckError is { Length: > 0 } error ? error : vm.IsChecking ? L.T("Sucht nach Updates …", "Checking for updates …")
            : vm.Settings.LastCheck is { } t ? L.T($"Geprüft {ViewModels.MainViewModel.When(t)}", $"Checked {ViewModels.MainViewModel.When(t)}") : L.T("Noch nicht geprüft", "Not checked yet");
        var more = vm.Updates.Count - list.Count;
        MoreUpdates.Visibility = Vis(more > 0);
        MoreUpdates.Content = L.T($"und {more} weitere im Fenster …", $"and {more} more in the window …");
        AllButton.Visibility = Vis(vm.HasUpdates);
        AllButton.Content = vm.UpdateCount == 1 ? L.T("Aktualisieren", "Update") : L.T("Alle aktualisieren", "Update all");
        CheckButton.Visibility = Vis(!vm.HasUpdates);

        static Visibility Vis(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOpen(object sender, RoutedEventArgs e) => Go("home");

    private void OnOpenApps(object sender, RoutedEventArgs e) => Go("apps");

    private void Go(string page)
    {
        CloseOnce();
        App.ShowWindow(page);
    }
}
