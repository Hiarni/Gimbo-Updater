using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using GimboUpdater.Core.Settings;

namespace GimboUpdater.App;

/// <summary>Fenster mit Seitenleiste; Schließen legt es in den Infobereich, „Beenden“ beendet ganz.</summary>
public partial class MainWindow : Window
{
    private const double DefaultWidth = 1080, DefaultHeight = 760;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Vm;
        if (App.Shots is null) RestorePlace(App.Vm.Settings.Window);
        App.Vm.SummaryChanged += UpdateDot;
        Loaded += (_, _) => UpdateDot();
        Closing += OnClosing;
    }

    public void ShowPage(string page)
    {
        if (page == "settings") NavSettings.IsChecked = true;
        else NavApps.IsChecked = true;
    }

    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (AppsPage is null || SettingsPage is null) return;
        var settings = NavSettings.IsChecked == true;
        AppsPage.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        SettingsPage.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateDot() => StateDot.Fill = (Brush)FindResource(App.Vm.DotKind switch
    {
        "New" => "UpdGlyph",
        "Info" => "InfoBrush",
        "Warn" => "WarnBrush",
        _ => "OkBrush",
    });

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

    // shortcut: prüft nur gegen die Fläche aller Bildschirme zusammen; reicht für abgesteckte Zweitbildschirme.
    private void RestorePlace(WindowPlace? p)
    {
        if (p is null || p.Width < MinWidth || p.Height < MinHeight || double.IsNaN(p.Left)) return;
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!screen.IntersectsWith(new Rect(p.Left + 40, p.Top, Math.Max(1, p.Width - 80), 32))) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = p.Left;
        Top = p.Top;
        Width = p.Width;
        Height = p.Height;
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
