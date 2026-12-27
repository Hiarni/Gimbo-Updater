using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace GimboUpdater.App;

/// <summary>Rahmenloses Fenster am Infobereich (Karte, Meldung) mit eigenem Schatten; die Karte schließt beim Fokusverlust genau einmal.</summary>
public class TrayPane : Window
{
    /// <summary>Durchsichtiger Rand für den Schatten, dient zugleich als Abstand zur Taskleiste.</summary>
    protected const double Shadow = 14;

    internal static bool Pinned { get; set; } // für die Bildschirmfotos: offen lassen
    private static readonly Dictionary<Type, TrayPane> Open = [];
    private static readonly Dictionary<Type, DateTime> ClosedAt = [];

    public bool IsClosing { get; private set; }
    protected bool CloseOnDeactivate { get; init; } = true;

    public TrayPane()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        SetResourceReference(FontFamilyProperty, "UiFont");
        SetResourceReference(ForegroundProperty, "Text1");
        UseLayoutRounding = true;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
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

    /// <summary>Eben erst zugegangen: dann hat derselbe Klick aufs Symbol sie durch Fokusverlust geschlossen.</summary>
    public static bool JustClosed<T>() where T : TrayPane => ClosedAt.TryGetValue(typeof(T), out var t) && DateTime.UtcNow - t < TimeSpan.FromMilliseconds(400);

    public static void CloseOpen<T>() where T : TrayPane
    {
        if (Open.TryGetValue(typeof(T), out var open)) open.CloseOnce();
    }

    public static void ShowNew<T>() where T : TrayPane, new()
    {
        var w = new T();
        Open[typeof(T)] = w;
        w.Show();
        w.Activate();
    }

    private double _above;

    /// <summary>Über der Taskleiste, rechts unten wie die Karten von Windows; <paramref name="above"/> rückt nach oben (gestapelte Meldungen).</summary>
    protected void PlaceBottomRight(double above = 0)
    {
        _above = above;
        // in Pixeln über Windows: WPF rechnet SystemParameters.WorkArea mit der Skalierung vom Programmstart, Left/Top mit der jetzigen
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero || System.Windows.Forms.Screen.PrimaryScreen is not { } screen) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        SetWindowPos(h, IntPtr.Zero, screen.WorkingArea.Right - (int)Math.Round(ActualWidth * dpi.DpiScaleX),
            screen.WorkingArea.Bottom - (int)Math.Round((ActualHeight + above) * dpi.DpiScaleY), 0, 0, 0x0001 | 0x0004 | 0x0010); // NOSIZE, NOZORDER, NOACTIVATE
    }

    /// <summary>Andere Skalierung, auch gleich nach dem Verschieben auf den Hauptbildschirm: mit der neuen Größe noch einmal ausrichten.</summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(() =>
        {
            if (!IsClosing) PlaceBottomRight(_above);
        });
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
}
