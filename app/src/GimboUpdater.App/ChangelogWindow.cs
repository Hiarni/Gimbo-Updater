using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>Alle Versionen zugeklappt, der erste Punkt als Vorschau.</summary>
public sealed class ChangelogWindow : Window
{
    public ChangelogWindow(IReadOnlyList<Changelog.Entry> entries)
    {
        Title = L.T("Gimbo Updater · Was ist neu", "Gimbo Updater · What's new");
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/icon-32.png"));
        Width = 600;
        Height = Math.Min(720, SystemParameters.WorkArea.Height - 80);
        MinWidth = 420;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var page = new StackPanel { Margin = new Thickness(24, 12, 24, 24) };
        page.Children.Add(new TextBlock { Text = L.T("Was ist neu", "What's new"), FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 8) });
        page.Children.Add(new Rectangle { Height = 3, Width = 44, RadiusX = 1.5, RadiusY = 1.5, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14), Fill = (Brush)FindResource("UpdGradient") });
        page.Children.Add(Accordion(entries));
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = page };
        Behaviors.Wheel.SetScrollPage(scroll, true);
        Content = scroll;
    }

    public static StackPanel Accordion(IEnumerable<Changelog.Entry> entries)
    {
        var res = Application.Current;
        var list = new StackPanel();
        var i = 0;
        foreach (var e in entries)
        {
            if (i++ == 1) list.Children.Add(new TextBlock { Text = L.T("FRÜHERE VERSIONEN", "EARLIER VERSIONS"), Style = (Style)res.FindResource("Group"), Margin = new Thickness(6, 10, 0, 2) });

            var body = new StackPanel { Margin = new Thickness(28, 0, 0, 8), Visibility = Visibility.Collapsed };
            foreach (var p in e.Points) body.Children.Add(Line("✓  " + p, 12.5, false));
            if (e.Fixes.Length > 0)
            {
                var head = Line(e.Fixes.Length == 1 ? L.T("1 Fehlerbehebung", "1 bug fix") : L.T($"{e.Fixes.Length} Fehlerbehebungen", $"{e.Fixes.Length} bug fixes"), 12, true);
                head.FontWeight = FontWeights.SemiBold;
                head.Margin = new Thickness(0, 8, 0, 2);
                body.Children.Add(head);
                foreach (var f in e.Fixes) body.Children.Add(Line("•  " + f, 12, true));
            }

            var chevron = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 11, Width = 22, VerticalAlignment = VerticalAlignment.Center };
            var preview = new TextBlock { Text = e.Points.FirstOrDefault() ?? e.Fixes.FirstOrDefault() ?? "", Style = (Style)res.FindResource("Sub"), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var header = new DockPanel();
            header.Children.Add(chevron);
            header.Children.Add(new TextBlock { Text = e.Version, FontWeight = FontWeights.Bold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(preview);
            var toggle = new Button { Content = header, Style = (Style)res.FindResource("Link"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 4, 0, 4) };
            toggle.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
            AutomationProperties.SetName(toggle, e.Version);
            toggle.Click += (_, _) =>
            {
                var open = body.Visibility != Visibility.Visible;
                body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                preview.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
                chevron.Text = open ? "" : "";
            };
            list.Children.Add(toggle);
            list.Children.Add(body);
        }
        return list;
    }

    private static TextBlock Line(string text, double size, bool muted)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
        t.SetResourceReference(TextBlock.ForegroundProperty, muted ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush");
        return t;
    }
}
