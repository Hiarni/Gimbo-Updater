using System.Windows;
using System.Windows.Input;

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

    /// <summary>Über der Taskleiste, rechts unten wie die Karten von Windows; <paramref name="above"/> rückt nach oben (gestapelte Meldungen).</summary>
    protected void PlaceBottomRight(double above = 0)
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth;
        Top = area.Bottom - ActualHeight - above;
    }
}
