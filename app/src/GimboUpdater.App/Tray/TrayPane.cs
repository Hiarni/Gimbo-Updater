using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace GimboUpdater.App;

/// <summary>Rahmenloses Fenster am Infobereich (Flyout, Menü, Fortschritt): runde Ecken wie Windows 11, schließt beim Fokusverlust genau einmal.</summary>
public class TrayPane : Window
{
    internal static bool Pinned { get; set; } // nur beim Entwickeln (--flyout): offen lassen, damit man es ansehen kann
    private static readonly Dictionary<Type, TrayPane> Open = [];
    private static readonly Dictionary<Type, DateTime> ClosedAt = [];

    public bool IsClosing { get; private set; }
    protected bool CloseOnDeactivate { get; init; } = true;

    public TrayPane()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        SourceInitialized += (_, _) =>
        {
            var round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND (Windows 11, älteres Windows ignoriert es)
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, sizeof(int));
        };
        Deactivated += (_, _) =>
        {
            if (CloseOnDeactivate && !Pinned) CloseOnce();
        };
        Closing += (_, _) => IsClosing = true;
        Closed += (_, _) =>
        {
            if (Open.TryGetValue(GetType(), out var w) && w == this)
            {
                Open.Remove(GetType());
                ClosedAt[GetType()] = DateTime.UtcNow;
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) CloseOnce();
        };
    }

    /// <summary>Close() während des Schließens ließ das Programm abstürzen (z. B. „Einstellungen“ holt ein anderes Fenster nach vorn).</summary>
    public void CloseOnce()
    {
        if (!IsClosing) Close();
    }

    public static bool IsOpen<T>() where T : TrayPane => Open.ContainsKey(typeof(T));

    public static void Toggle<T>() where T : TrayPane, new()
    {
        if (Open.TryGetValue(typeof(T), out var open))
        {
            open.CloseOnce();
            return;
        }
        // Der Klick aufs Symbol hat es eben schon durch Fokusverlust geschlossen: nicht gleich wieder öffnen
        if (ClosedAt.TryGetValue(typeof(T), out var t) && DateTime.UtcNow - t < TimeSpan.FromMilliseconds(400)) return;
        var w = new T();
        Open[typeof(T)] = w;
        w.Show();
        w.Activate();
    }

    protected void PlaceBottomRight()
    {
        var area = SystemParameters.WorkArea; // über der Taskleiste, rechts unten wie die Windows-Flyouts
        Left = area.Right - ActualWidth - 12;
        Top = area.Bottom - ActualHeight - 12;
    }

    /// <summary>Links oberhalb des Mauszeigers (Bildschirmpixel), im Arbeitsbereich.</summary>
    protected void PlaceAtCursor()
    {
        var p = System.Windows.Forms.Cursor.Position;
        var dpi = VisualTreeHelper.GetDpi(this); // shortcut: DPI des Fensters, bei Bildschirmen mit verschiedener Skalierung ungenau
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left + 8, Math.Min(p.X / dpi.DpiScaleX - ActualWidth, area.Right - ActualWidth - 8));
        Top = Math.Max(area.Top + 8, Math.Min(p.Y / dpi.DpiScaleY - ActualHeight, area.Bottom - ActualHeight - 8));
    }

    public static TextBlock Glyph(string g, double size, Brush brush) => new()
    {
        Text = g,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = size,
        Foreground = brush,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static StackPanel IconText(string glyph, string text)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        var g = Glyph(glyph, 14, SystemColors.ControlTextBrush);
        g.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        g.Margin = new Thickness(0, 0, 8, 0);
        p.Children.Add(g);
        p.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return p;
    }

    /// <summary>Punkt im Kopf: Akzent bei Updates, Blau bei Arbeit, Gelb bei Fehler, Grün wenn alles aktuell.</summary>
    public static Brush DotBrush() => (Brush)Application.Current.FindResource(App.Vm.DotKind switch
    {
        "New" => "UpdGlyph",
        "Info" => "InfoBrush",
        "Warn" => "WarnBrush",
        _ => "OkBrush",
    });

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
