using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>Rechtsklick aufs Symbol: eigenes Menü im Stil der App statt des grauen Windows-Menüs.</summary>
public partial class TrayMenu : TrayPane
{
    public TrayMenu()
    {
        InitializeComponent();
        var vm = App.Vm;
        StateText.Text = vm.Headline;
        Dot.Fill = DotBrush();
        Add("\uE8A7", L.T("Fenster öffnen", "Open window"), () => App.ShowWindow("apps"));
        if (vm.UpdateCount > 0 && vm.Busy is null)
            Add("\uE896", vm.UpdateCount == 1 ? L.T("Update installieren", "Install update") : L.T($"Alle {vm.UpdateCount} Updates installieren", $"Install all {vm.UpdateCount} updates"),
                () => vm.UpdateAllCommand.Execute(null), Accent);
        Add("\uE72C", L.T("Jetzt nach Updates suchen", "Check for updates now"), () => vm.CheckCommand.Execute(null), enabled: !vm.IsChecking);
        Separator();
        // Schnell umschalten, was mit neuen Versionen geschieht
        var auto = vm.Mode == UpdateMode.Auto;
        Add(auto ? "\uE73E" : "", L.T("Automatisch installieren", "Install automatically"), () => vm.Mode = auto ? UpdateMode.Notify : UpdateMode.Auto);
        Add("\uE713", L.T("Einstellungen", "Settings"), () => App.ShowWindow("settings"));
        Separator();
        Add("\uE7E8", L.T("Beenden", "Exit"), App.Quit, Red);
        Loaded += (_, _) =>
        {
            PlaceAtCursor();
            ((Button)Items.Children[0]).Focus(); // Pfeiltasten und Enter gehen sofort
        };
    }

    private static readonly Color Accent = Color.FromRgb(0x22, 0xA9, 0x91), Red = Color.FromRgb(0xE0, 0x6C, 0x6C);

    private void Add(string glyph, string text, Action action, Color? color = null, bool enabled = true)
    {
        var g = Glyph(glyph, 15, new SolidColorBrush(color ?? Accent));
        g.Width = 18;
        g.Margin = new Thickness(0, 0, 12, 0);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(g);
        row.Children.Add(new TextBlock { Text = text, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Style = (Style)FindResource("MenuRow"), Content = row, IsEnabled = enabled };
        b.Click += (_, _) =>
        {
            CloseOnce();
            action();
        };
        Items.Children.Add(b);
    }

    private void Separator()
    {
        var r = new Rectangle { Height = 1, Margin = new Thickness(12, 5, 12, 5) };
        r.SetResourceReference(Shape.FillProperty, "CardStrokeColorDefaultBrush");
        Items.Children.Add(r);
    }
}
