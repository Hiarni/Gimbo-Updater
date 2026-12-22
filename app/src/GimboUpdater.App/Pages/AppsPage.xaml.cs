using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.Pages;

public partial class AppsPage : UserControl
{
    public AppsPage()
    {
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);
        SizeChanged += (_, _) => Arrange();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel old) old.PropertyChanged -= OnVm;
            if (e.NewValue is MainViewModel vm) vm.PropertyChanged += OnVm;
            Arrange();
        };
    }

    /// <summary>Ab dieser Breite der Seite stehen beide Spalten nebeneinander.</summary>
    private const double TwoColumns = 1080;

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ShowAvailable)) Arrange();
    }

    /// <summary>Breit: Windows-Apps links, weitere Downloads rechts (bis PageWide). Schmal oder ohne rechte Spalte: untereinander, bis PageNarrow.</summary>
    private void Arrange()
    {
        var right = DataContext is MainViewModel { ShowAvailable: true };
        var wide = right && ActualWidth >= TwoColumns;
        Body.MaxWidth = (double)FindResource(wide ? "PageWide" : "PageNarrow");
        GapCol.Width = new GridLength(wide ? 28 : 0);
        RightCol.Width = wide ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(Right, wide ? 2 : 0);
        Grid.SetRow(Right, wide ? 0 : 1);
        Right.Margin = new Thickness(0, wide ? 0 : 10, 0, 0);
    }

    private void OnMore(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AppItem item } button) return;
        var menu = BuildMenu(App.Vm, item);
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>Erst Aktionen, dann Springen, zuletzt die Update-Regel für diese App (wie die anderen Gimbo-Menüs).</summary>
    public static ContextMenu BuildMenu(MainViewModel vm, AppItem item)
    {
        var menu = new ContextMenu { MinWidth = 260 };
        menu.Items.Add(Caption(item.Name));
        if (item.Installed?.Exe is not null) menu.Items.Add(Item(L.T("Öffnen", "Open"), "\uE8A7", () => item.OpenCommand.Execute(null)));
        menu.Items.Add(Item(L.T("Auf GitHub ansehen", "View on GitHub"), "\uE774", () => item.GitHubCommand.Execute(null)));
        if (item.Installed?.Folder is { } folder && Directory.Exists(folder))
            menu.Items.Add(Item(L.T("Im Ordner zeigen", "Show in folder"), "\uE838", () => App.OpenUrl(folder)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Caption(L.T("Updates für diese App", "Updates for this app")));
        var current = vm.Settings.Apps.TryGetValue(item.Repo, out var o) ? o.Policy : AppPolicy.Default;
        var general = vm.Settings.Mode switch
        {
            UpdateMode.Auto => L.T("Automatisch", "Automatic"),
            UpdateMode.Notify => L.T("Nur Hinweis", "Notify only"),
            _ => L.T("Aus", "Off"),
        };
        foreach (var (policy, text) in new[]
                 {
                     (AppPolicy.Default, L.T($"Wie eingestellt ({general})", $"As set ({general})")),
                     (AppPolicy.Auto, L.T("Automatisch installieren", "Install automatically")),
                     (AppPolicy.Notify, L.T("Nur Hinweis", "Notify only")),
                     (AppPolicy.Ignore, L.T("Ignorieren", "Ignore")),
                 })
        {
            var p = policy;
            menu.Items.Add(Item(text, current == p ? "\uE73E" : "", () => vm.SetPolicy(item, p)));
        }
        if (item.HasUpdate && item.Release is { } r)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Item(L.T($"Version {r.VersionText} überspringen", $"Skip version {r.VersionText}"), "\uE72A", () => vm.Skip(item)));
        }
        return menu;
    }

    private static MenuItem Caption(string text) => new()
    {
        Header = new TextBlock { Text = text.ToUpper(L.Culture), FontSize = 11, FontWeight = FontWeights.SemiBold, Opacity = 0.7 },
        IsHitTestVisible = false,
        Focusable = false,
    };

    private static MenuItem Item(string text, string glyph, Action click)
    {
        var item = new MenuItem
        {
            Header = text.Replace("_", "__"),
            Icon = new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14 },
        };
        item.Click += (_, _) => click();
        return item;
    }
}
