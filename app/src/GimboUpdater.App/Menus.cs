using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace GimboUpdater.App;

/// <summary>Menüs im Stil der App: „…“ an einer App und Rechtsklick aufs Symbol im Infobereich.</summary>
public static class Menus
{
    /// <summary>Erst Aktionen, dann die Update-Regel für diese App, zuletzt Überspringen.</summary>
    public static ContextMenu ForApp(MainViewModel vm, AppItem item)
    {
        var menu = new ContextMenu { MinWidth = 280 };
        if (item.Installed?.Exe is not null) menu.Items.Add(Item(L.T("Öffnen", "Open"), SymbolRegular.Open24, () => item.OpenCommand.Execute(null)));
        menu.Items.Add(Item(L.T("Auf GitHub ansehen", "View on GitHub"), SymbolRegular.Globe24, () => item.GitHubCommand.Execute(null)));
        if (item.Installed?.Folder is { } folder && Directory.Exists(folder))
            menu.Items.Add(Item(L.T("Im Ordner zeigen", "Show in folder"), SymbolRegular.FolderOpen24, () => App.OpenUrl(folder)));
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
            menu.Items.Add(Item(text, null, () => vm.SetPolicy(item, policy), isChecked: current == policy));
        if (item.HasUpdate && item.Release is { } r)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Item(L.T($"Version {r.VersionText} überspringen", $"Skip version {r.VersionText}"), SymbolRegular.Next24, () => vm.Skip(item)));
        }
        return menu;
    }

    public static ContextMenu ForTray(MainViewModel vm)
    {
        var menu = new ContextMenu { MinWidth = 290 };
        menu.Items.Add(Status(vm));
        menu.Items.Add(new Separator());
        var open = Item(L.T("Gimbo Updater öffnen", "Open Gimbo Updater"), SymbolRegular.WindowNew24, () => App.ShowWindow("home"));
        open.FontWeight = FontWeights.SemiBold;
        menu.Items.Add(open);
        if (vm.CanUpdateAll)
            menu.Items.Add(Item(vm.UpdateCount == 1 ? L.T("Update installieren", "Install update") : L.T($"Alle {vm.UpdateCount} Updates installieren", $"Install all {vm.UpdateCount} updates"),
                SymbolRegular.ArrowDownload24, () => vm.UpdateAllCommand.Execute(null)));
        if (vm.CanCancelWork) menu.Items.Add(Item(L.T("Laden abbrechen", "Cancel download"), SymbolRegular.Dismiss24, () => vm.CancelWorkCommand.Execute(null)));
        menu.Items.Add(Item(L.T("Jetzt nach Updates suchen", "Check for updates now"), SymbolRegular.ArrowClockwise24, () => vm.CheckCommand.Execute(null), !vm.IsChecking));
        menu.Items.Add(new Separator());
        // schnell umschalten, was mit neuen Versionen geschieht
        var auto = vm.Mode == UpdateMode.Auto;
        menu.Items.Add(Item(L.T("Automatisch installieren", "Install automatically"), null, () => vm.Mode = auto ? UpdateMode.Notify : UpdateMode.Auto, isChecked: auto));
        menu.Items.Add(Item(L.T("Einstellungen", "Settings"), SymbolRegular.Settings24, () => App.ShowWindow("settings")));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("Beenden", "Exit"), SymbolRegular.Power24, App.Quit));
        return menu;
    }

    /// <summary>Oberste Zeile: Zustand, nicht anklickbar.</summary>
    private static MenuItem Status(MainViewModel vm)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
        panel.Children.Add(new TextBlock { Text = vm.Headline });
        var detail = new TextBlock
        {
            Text = vm.CheckError is { Length: > 0 } error ? error : vm.CurrentText + (vm.Settings.LastCheck is null ? "" : L.T(" · geprüft ", " · checked ") + vm.CheckedText),
            FontSize = 11.5,
            Margin = new Thickness(0, 2, 0, 0),
        };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "Text3");
        panel.Children.Add(detail);
        return new MenuItem
        {
            Header = panel,
            Icon = new SymbolIcon { Symbol = vm.DotKind == "Ok" ? SymbolRegular.CheckmarkCircle24 : SymbolRegular.ArrowSync24, FontSize = 16, Foreground = KindBrush.Of(vm.DotKind) },
            Focusable = false,
            IsHitTestVisible = false,
        };
    }

    private static MenuItem Caption(string text) => new()
    {
        Header = new TextBlock { Text = text.ToUpper(L.Culture), Style = (Style)Application.Current.FindResource("Caps"), Margin = new Thickness(-28, 0, 0, 0) },
        MinHeight = 26,
        Focusable = false,
        IsHitTestVisible = false,
    };

    private static MenuItem Item(string text, SymbolRegular? icon, Action click, bool enabled = true, bool isChecked = false)
    {
        var item = new MenuItem
        {
            Header = text.Replace("_", "__"),
            IsEnabled = enabled,
            IsChecked = isChecked,
            Icon = icon is { } symbol ? new SymbolIcon { Symbol = symbol, FontSize = 16 } : null,
        };
        item.Click += (_, _) => click();
        return item;
    }
}
