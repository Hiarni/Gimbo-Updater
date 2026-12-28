using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GimboUpdater.Core.Util;
using Wpf.Ui.Controls;

namespace GimboUpdater.App;

/// <summary>Eigene Meldung über dem Infobereich statt der Windows-Sprechblase; nimmt nie den Fokus, geht nach 9 s, höchstens drei übereinander.</summary>
public partial class Toast : TrayPane
{
    private const int Max = 3;
    private static readonly List<Toast> Shown = []; // älteste zuerst, sie steht unten
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(9) };

    internal Toast(string kind, string title, string text)
    {
        CloseOnDeactivate = false;
        InitializeComponent();
        Head.Text = title;
        Info.Text = text;
        Tint.Background = new LinearGradientBrush([Stop(0x3C, 0), Stop(0, 1)], new Point(0, 0), new Point(0.62, 0.9));
        Tile.Background = KindBrush.Of(kind, 0x38);
        KindIcon.Foreground = KindBrush.Of(kind);
        KindIcon.Symbol = kind switch
        {
            "New" => SymbolRegular.ArrowDownload24,
            "Error" => SymbolRegular.ErrorCircle24,
            _ => SymbolRegular.Checkmark24,
        };
        var updates = App.Vm.UpdateCount;
        AllButton.Content = updates > 1 ? L.T("Alle aktualisieren", "Update all") : L.T("Aktualisieren", "Update");
        AllButton.Visibility = kind == "New" && App.Vm.CanUpdateAll ? Visibility.Visible : Visibility.Collapsed;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW: nie in den Vordergrund, nicht in Alt+Tab
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80);
        };
        Loaded += (_, _) => Stack();
        // Maus darüber: stehen lassen
        MouseEnter += (_, _) => _timer.Stop();
        MouseLeave += (_, _) => _timer.Start();
        _timer.Tick += (_, _) => CloseOnce();
        Closed += (_, _) =>
        {
            _timer.Stop();
            Shown.Remove(this);
            Stack();
        };
        _timer.Start();

        // gebunden: folgt einem Wechsel des Designs, solange die Meldung steht
        GradientStop Stop(byte alpha, double at)
        {
            var stop = new GradientStop { Offset = at };
            BindingOperations.SetBinding(stop, GradientStop.ColorProperty, new Binding(nameof(SolidColorBrush.Color)) { Source = KindBrush.Of(kind, alpha) });
            return stop;
        }
    }

    /// <param name="kind">New, Ok oder Error.</param>
    public static void Notify(string kind, string title, string text)
    {
        if (App.Shots is not null || Application.Current is null) return;
        if (IsOpen<Flyout>() && kind != "Error") return; // die Karte zeigt es schon
        while (Shown.Count >= Max) Shown[0].CloseOnce();
        var toast = new Toast(kind, title, text);
        Shown.Add(toast);
        toast.Show();
    }

    private static void Stack()
    {
        double above = 0;
        foreach (var t in Shown.Where(t => t.IsLoaded))
        {
            t.PlaceBottomRight(above);
            above += t.ActualHeight - Shadow; // Schattenränder dürfen sich überdecken
        }
    }

    private void OnAll(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        App.Vm.UpdateAllCommand.Execute(null);
    }

    private void OnShow(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        App.ShowWindow("home");
    }

    private void OnClose(object sender, RoutedEventArgs e) => CloseOnce();

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLong(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLong(nint hwnd, int index, nint value);
}
