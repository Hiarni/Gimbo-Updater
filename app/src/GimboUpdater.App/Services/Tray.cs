using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using GimboUpdater.Core.Util;
using Forms = System.Windows.Forms;

namespace GimboUpdater.App.Services;

/// <summary>Symbol im Infobereich: Punkt bei Updates (Akzent) und bei Arbeit (Blau); links Karte, rechts Menü, doppelt Fenster.</summary>
public sealed class Tray : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Icon[] _states;
    private int _state = -1;

    public Tray()
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/GimboUpdater.ico"))?.Stream;
        var icon = stream != null ? new Icon(stream, Forms.SystemInformation.SmallIconSize) : SystemIcons.Application;
        _states = [icon, Dot(icon, Color.FromArgb(0x22, 0xA9, 0x91)), Dot(icon, Color.FromArgb(0x4F, 0x8C, 0xFF)), Dot(icon, Color.FromArgb(0xD9, 0xA2, 0x1B))];
        _icon = new Forms.NotifyIcon { Icon = icon, Text = "Gimbo Updater", Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) TrayPane.Toggle<Flyout>();
            else if (e.Button == Forms.MouseButtons.Right) TrayPane.Toggle<TrayMenu>();
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != Forms.MouseButtons.Left) return;
            if (TrayPane.IsOpen<Flyout>()) TrayPane.Toggle<Flyout>();
            App.ShowWindow("apps");
        };
        App.Vm.SummaryChanged += Update;
        Update();
    }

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
            using var ring = new SolidBrush(Color.FromArgb(28, 28, 32));
            using var fill = new SolidBrush(c);
            g.FillEllipse(ring, x - 1, y - 1, d + 1, d + 1);
            g.FillEllipse(fill, x, y, d - 1, d - 1);
        }
        return Icon.FromHandle(bmp.GetHicon()); // shortcut: vier Symbol-Handles leben bis zum Programmende, einmal erzeugt
    }

    public void Dispose()
    {
        App.Vm.SummaryChanged -= Update;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
