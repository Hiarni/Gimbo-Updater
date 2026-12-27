using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>Fenster mit Seitenleiste; Schließen legt es in den Infobereich, „Beenden“ beendet ganz.</summary>
public partial class MainWindow : Window
{
    private const double DefaultWidth = 1280, DefaultHeight = 860;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Vm;
        FitToScreen();
        if (App.Shots is null) RestorePlace(App.Vm.Settings.Window);
        NavHome.IsChecked = true; // nach dem Start immer die Übersicht
        App.Vm.PropertyChanged += OnVm;
        UpdateNavToggle();
        StateChanged += (_, _) => UpdateMaxState();
        UpdateMaxState();
        Closing += OnClosing;
    }

    /// <summary>home, apps oder settings.</summary>
    public void ShowPage(string page) => (page switch
    {
        "apps" => NavApps,
        "settings" => NavSettings,
        _ => NavHome,
    }).IsChecked = true;

    private void OnNav(object sender, RoutedEventArgs e)
    {
        HomePage.Visibility = Shown(NavHome);
        AppsPage.Visibility = Shown(NavApps);
        SettingsPage.Visibility = Shown(NavSettings);
        if (sender == NavSettings) SettingsPage.ShowTab("general");

        static Visibility Shown(RadioButton nav) => nav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.NavLabels)) UpdateNavToggle();
    }

    private void UpdateNavToggle()
    {
        var text = App.Vm.NavLabels ? L.T("Seitenleiste schmal, nur Symbole", "Narrow sidebar, icons only") : L.T("Seitenleiste breit, mit Beschriftung", "Wide sidebar with labels");
        NavToggle.ToolTip = text;
        System.Windows.Automation.AutomationProperties.SetName(NavToggle, text);
    }

    private void UpdateMaxState()
    {
        // WindowChrome ragt maximiert über den Bildschirmrand hinaus: Rand ausgleichen
        Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        MaxButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnExit(object sender, RoutedEventArgs e) => App.Quit();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (App.Shots is null && IsLoaded) App.Vm.Settings.Window = CurrentPlace();
        if (App.Exiting) return;
        // Läuft im Infobereich weiter
        e.Cancel = true;
        App.Vm.Save();
        Hide();
    }

    private WindowPlace CurrentPlace()
    {
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        return new WindowPlace { Left = r.Left, Top = r.Top, Width = r.Width, Height = r.Height, Maximized = WindowState == WindowState.Maximized };
    }

    // kleine Laptops oder hohe Skalierung: nie größer als der Bildschirm starten
    private void FitToScreen()
    {
        var area = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, area.Width);
        MinHeight = Math.Min(MinHeight, area.Height);
        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
    }

    // shortcut: prüft nur gegen die Fläche aller Bildschirme zusammen; reicht für abgesteckte Zweitbildschirme.
    private void RestorePlace(WindowPlace? p)
    {
        if (p is null || !double.IsFinite(p.Left) || !double.IsFinite(p.Top) || !(p.Width > 0) || !(p.Height > 0)) return;
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!screen.IntersectsWith(new Rect(p.Left + 40, p.Top, Math.Max(1, p.Width - 80), 32))) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = p.Left;
        Top = p.Top;
        Width = Math.Max(MinWidth, p.Width);
        Height = Math.Max(MinHeight, p.Height);
        if (p.Maximized) WindowState = WindowState.Maximized;
    }

    /// <summary>Ursprüngliche Größe, mittig auf dem Bildschirm des Fensters, nicht maximiert.</summary>
    public void ResetPlace()
    {
        WindowState = WindowState.Normal;
        var screen = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        double left = screen.Left / dpi.DpiScaleX, top = screen.Top / dpi.DpiScaleY, w = screen.Width / dpi.DpiScaleX, h = screen.Height / dpi.DpiScaleY;
        Width = Math.Min(DefaultWidth, w);
        Height = Math.Min(DefaultHeight, h);
        Left = left + (w - Width) / 2;
        Top = top + (h - Height) / 2;
        App.Vm.Settings.Window = null;
        App.Vm.Save();
    }
}
