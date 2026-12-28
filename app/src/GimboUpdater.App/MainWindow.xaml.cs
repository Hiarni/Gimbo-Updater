using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using GimboUpdater.App.Controls;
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

    /// <summary>
    /// Zeigen ohne weißes Aufblitzen: Die Fläche eines gerade gezeigten Fensters ist leer und Windows zeigt sie weiß, bis WPF das erste Bild liefert.
    /// Darum verborgen zeigen, in der Farbe des Designs füllen und erst dann sichtbar machen.
    /// </summary>
    public void ShowPainted()
    {
        if (Hwnd == IntPtr.Zero) SourceInitialized += (_, _) => Cloak(true); // das erste Mal entsteht das Fenster erst in Show
        else Cloak(true);
        try
        {
            Show();
            PaintGround();
        }
        finally { Cloak(false); }

        void Cloak(bool on)
        {
            var value = on ? 1 : 0;
            _ = DwmSetWindowAttribute(Hwnd, 13, ref value, sizeof(int)); // DWMWA_CLOAK
        }
    }

    private IntPtr Hwnd => new WindowInteropHelper(this).Handle;

    private void PaintGround()
    {
        var dc = GetDC(Hwnd);
        if (dc == IntPtr.Zero) return;
        using (var g = System.Drawing.Graphics.FromHdc(dc))
        {
            var c = Design.Color("Bg0");
            g.Clear(System.Drawing.Color.FromArgb(c.R, c.G, c.B));
        }
        _ = ReleaseDC(Hwnd, dc);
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
        System.Windows.Automation.AutomationProperties.SetName(MaxButton, WindowState == WindowState.Maximized ? L.T("Verkleinern", "Restore") : L.T("Maximieren", "Maximize"));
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
        var dpi = VisualTreeHelper.GetDpi(this);
        return new WindowPlace
        {
            Left = r.Left * dpi.DpiScaleX, Top = r.Top * dpi.DpiScaleY, Width = r.Width * dpi.DpiScaleX, Height = r.Height * dpi.DpiScaleY,
            Maximized = WindowState == WindowState.Maximized, Pixels = true,
        };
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

    /// <summary>In Bildschirmpunkten, sobald es das Fenster gibt: Left/Top rechnet WPF vorher mit der Skalierung des Hauptbildschirms.</summary>
    private void RestorePlace(WindowPlace? p)
    {
        if (p is null || !double.IsFinite(p.Left) || !double.IsFinite(p.Top) || !(p.Width > 0) || !(p.Height > 0)) return;
        var old = p.Pixels ? 1 : VisualTreeHelper.GetDpi(this).DpiScaleX;
        var r = new Rect(p.Left * old, p.Top * old, p.Width * old, p.Height * old);
        if (!OnScreen(r)) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (_, _) =>
        {
            // still im Infobereich gestartet und der Bildschirm seither abgesteckt
            if (!OnScreen(r))
            {
                ResetPlace();
                return;
            }
            // zweimal: beim Wechsel auf einen anders skalierten Bildschirm ändert Windows dazwischen die Größe
            for (var i = 0; i < 2; i++)
                SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, (int)r.X, (int)r.Y, (int)r.Width, (int)r.Height, 0x0004 | 0x0010); // NOZORDER, NOACTIVATE
            if (p.Maximized) WindowState = WindowState.Maximized;
        };
    }

    /// <summary>Titelleiste (in Bildschirmpunkten) auf einem angeschlossenen Bildschirm zu fassen?</summary>
    private static bool OnScreen(Rect r)
    {
        var title = new System.Drawing.Rectangle((int)r.X + 40, (int)r.Y, Math.Max(1, (int)r.Width - 80), 32);
        return System.Windows.Forms.Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(title));
    }

    /// <summary>Vor dem Zeigen aus dem Infobereich: der Bildschirm kann inzwischen abgesteckt sein.</summary>
    public void EnsureOnScreen()
    {
        if (new WindowInteropHelper(this).Handle == IntPtr.Zero) return; // noch nie gezeigt: RestorePlace hat geprüft
        var p = CurrentPlace();
        if (!OnScreen(new Rect(p.Left, p.Top, p.Width, p.Height))) ResetPlace();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    /// <summary>Ursprüngliche Größe, mittig auf dem Bildschirm des Fensters, nicht maximiert.</summary>
    public void ResetPlace()
    {
        WindowState = WindowState.Normal;
        var hwnd = new WindowInteropHelper(this).Handle;
        var screen = System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea;
        // erst hinüber: ist der Bildschirm anders skaliert, gilt ab da dessen Skalierung
        SetWindowPos(hwnd, IntPtr.Zero, screen.Left, screen.Top, 0, 0, 0x0001 | 0x0004 | 0x0010); // NOSIZE, NOZORDER, NOACTIVATE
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
