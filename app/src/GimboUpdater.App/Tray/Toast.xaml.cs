using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>Eigene Meldung über dem Infobereich statt der Windows-Sprechblase; nimmt nie den Fokus, geht nach 8 s.</summary>
public partial class Toast : TrayPane
{
    private static Toast? _current;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(8) };

    private Toast(string title, string text, bool error)
    {
        CloseOnDeactivate = false;
        InitializeComponent();
        Head.Text = title;
        Info.Text = text;
        ShowButton.Content = L.T("Anzeigen", "Show");
        CloseButton.Content = Glyph("\uE711", 11, CloseButton.Foreground);
        var c = ((SolidColorBrush)FindResource(error ? "ErrBrush" : "UpdGlyph")).Color;
        KindIcon.Background = new SolidColorBrush(Color.FromArgb(0x30, c.R, c.G, c.B));
        KindIcon.Child = Glyph(error ? "\uE783" : "\uE896", 14, new SolidColorBrush(c));
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW: nie in den Vordergrund, nicht in Alt+Tab
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80);
        };
        Loaded += (_, _) => PlaceBottomRight();
        // Maus darüber: stehen lassen
        MouseEnter += (_, _) => _timer.Stop();
        MouseLeave += (_, _) => _timer.Start();
        _timer.Tick += (_, _) => CloseOnce();
        Closed += (_, _) =>
        {
            _timer.Stop();
            if (_current == this) _current = null;
        };
        _timer.Start();
    }

    public static void Notify(string title, string text, bool error = false)
    {
        if (App.Shots is not null || Application.Current is null) return;
        _current?.CloseOnce();
        if (IsOpen<Flyout>()) return; // die Karte zeigt es schon
        _current = new Toast(title, text, error);
        _current.Show();
    }

    private void OnShow(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        App.ShowWindow("apps");
    }

    private void OnClose(object sender, RoutedEventArgs e) => CloseOnce();

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLong(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLong(nint hwnd, int index, nint value);
}
