using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using GimboUpdater.Core.Util;
using Forms = System.Windows.Forms;

namespace GimboUpdater.App.Services;

/// <summary>Symbol im Infobereich: Punkt bei Updates (Blau), bei Arbeit (Türkis) und Fehler (Gelb); links Karte, rechts Menü, doppelt Fenster.</summary>
public sealed class Tray : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Icon[] _states;
    private int _state = -1;
    private ContextMenu? _menu;
    private DateTime _lastDouble;

    public Tray()
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/GimboUpdater.ico"))?.Stream;
        var icon = stream != null ? new Icon(stream, Forms.SystemInformation.SmallIconSize) : SystemIcons.Application;
        _states = [icon, Dot(icon, Color.FromArgb(0x4F, 0x8B, 0xEF)), Dot(icon, Color.FromArgb(0x19, 0xB3, 0xC4)), Dot(icon, Color.FromArgb(0xF5, 0xB8, 0x3D))];
        _icon = new Forms.NotifyIcon { Icon = icon, Text = "Gimbo Updater", Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ToggleCard();
            else if (e.Button == Forms.MouseButtons.Right) ShowMenu();
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != Forms.MouseButtons.Left) return;
            _lastDouble = DateTime.UtcNow;
            TrayPane.CloseOpen<Flyout>();
            App.ShowWindow("home");
        };
        App.Vm.SummaryChanged += Update;
        Update();
    }

    private void ToggleCard()
    {
        if (TrayPane.IsOpen<Flyout>())
        {
            TrayPane.CloseOpen<Flyout>();
            return;
        }
        // derselbe Klick hat die Karte eben schon durch Fokusverlust geschlossen: nicht gleich wieder öffnen
        if (TrayPane.JustClosed<Flyout>()) return;
        // der erste Klick eines Doppelklicks soll die Karte nicht kurz aufblitzen lassen: etwas warten
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime * 0.6) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (App.Exiting || TrayPane.IsOpen<Flyout>() || (DateTime.UtcNow - _lastDouble).TotalMilliseconds < Forms.SystemInformation.DoubleClickTime * 2) return;
            TrayPane.ShowNew<Flyout>();
        };
        timer.Start();
    }

    private void ShowMenu()
    {
        TrayPane.CloseOpen<Flyout>();
        if (_menu?.IsOpen == true) _menu.IsOpen = false;
        var menu = Menus.ForTray(App.Vm);
        menu.Placement = PlacementMode.MousePoint;
        menu.Closed += (_, _) =>
        {
            if (_menu == menu) _menu = null;
        };
        _menu = menu;
        menu.IsOpen = true;
        // ohne Vordergrund schließt das Menü nicht, wenn man daneben klickt, und Pfeiltasten und Esc gehen nicht
        if (PresentationSource.FromVisual(menu) is HwndSource source) SetForegroundWindow(source.Handle);
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    private void Update()
    {
        var vm = App.Vm;
        var s = vm.DotKind switch
        {
            "New" => 1,
            "Info" => 2,
            "Warn" => 3,
            _ => 0,
        };
        if (s != _state) _icon.Icon = _states[_state = s];
        var t = "Gimbo Updater · " + vm.Headline;
        _icon.Text = t.Length > 127 ? t[..127] : t;
    }

    private static Icon Dot(Icon icon, Color c)
    {
        using var bmp = icon.ToBitmap();
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var d = bmp.Width * 0.46f;
            var x = bmp.Width - d;
            var y = bmp.Height - d;
            using var ring = new SolidBrush(Color.FromArgb(0x07, 0x08, 0x0C));
            using var fill = new SolidBrush(c);
            g.FillEllipse(ring, x - 1, y - 1, d + 1, d + 1);
            g.FillEllipse(fill, x, y, d - 1, d - 1);
        }
        return Icon.FromHandle(bmp.GetHicon()); // shortcut: vier Symbol-Handles leben bis zum Programmende, einmal erzeugt
    }

    public void Dispose()
    {
        App.Vm.SummaryChanged -= Update;
        _menu?.SetCurrentValue(ContextMenu.IsOpenProperty, false);
        _icon.Visible = false;
        _icon.Dispose();
    }
}
