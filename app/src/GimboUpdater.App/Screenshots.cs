using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>--screenshots &lt;Ordner&gt; [--lang en] [--theme light|warm]: Beispieldaten, Fenster, Karte, Menüs und Meldungen als PNG, dann Ende.</summary>
internal static class Screenshots
{
    public static async Task RunAsync(string folder)
    {
        var vm = App.Vm;
        vm.SetDemo(Fill);
        var w = (MainWindow)Application.Current.MainWindow!;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = 40;
        w.Top = 40;
        w.Width = 1280;
        w.Height = 960;
        w.Show();
        await Window("home", "overview");
        var theme = vm.Theme;
        vm.Theme = ThemeChoice.Light;
        await Shot(w, "overview-light");
        vm.Theme = ThemeChoice.Warm;
        await Shot(w, "overview-warm");
        vm.Theme = theme;
        await Window("apps", "apps");
        vm.NavLabels = false; // schmale Seitenleiste zeigen
        vm.ShowNotice(L.T("In Downloads gespeichert: Gimbo-Backup-v2.9.0.zip", "Saved to Downloads: Gimbo-Backup-v2.9.0.zip"));
        vm.NoticeHasFolder = true;
        w.Width = 1000;
        await Window("home", "compact");
        vm.CloseNoticeCommand.Execute(null);
        vm.NavLabels = true;
        w.Width = 1280;
        w.Height = 820;
        await Window("settings", "settings");
        w.SettingsPage.ShowTab("updates");
        await Shot(w, "updates");
        w.SettingsPage.ShowTab("about");
        await Shot(w, "about");

        TrayPane.Pinned = true;
        var flyout = new Flyout();
        flyout.Show();
        await Shot(flyout, "flyout");
        flyout.CloseOnce();

        var backup = vm.Items.First(i => i.Repo == "Gimbo-Backup");
        await Menu(Menus.ForTray(vm), "menu");
        await Menu(Menus.ForApp(vm, backup), "menu-app");

        await Card("toast", "New", L.T("3 Updates für Gimbo-Apps", "3 updates for Gimbo apps"), "Backup 2.9.0 · " + L.T("Konverter", "Converter") + " 4.1.0 · Viewer 1.2.0");
        await Card("toast-done", "Ok", L.T("Gimbo Backup aktualisiert", "Gimbo Backup updated"), L.T("Version 2.9.0 ist installiert.", "Version 2.9.0 is installed."));
        await Card("toast-error", "Error", L.T("Gimbo Backup nicht aktualisiert", "Gimbo Backup not updated"), L.T("Die Signatur stimmt nicht. Es wurde nichts installiert.", "The signature does not match. Nothing was installed."));
        App.Quit();

        async Task Window(string page, string name)
        {
            w.ShowPage(page);
            await Shot(w, name);
        }

        async Task Shot(Window window, string name)
        {
            await Settle();
            Shoot((FrameworkElement)window.Content, Path.Combine(folder, name + ".png"));
        }

        async Task Menu(ContextMenu menu, string name)
        {
            menu.StaysOpen = true;
            menu.PlacementTarget = w;
            menu.Placement = PlacementMode.Center;
            menu.IsOpen = true;
            await Settle();
            Shoot(menu, Path.Combine(folder, name + ".png"));
            menu.IsOpen = false;
        }

        async Task Card(string name, string kind, string title, string text)
        {
            var toast = new Toast(kind, title, text);
            toast.Show();
            await Shot(toast, name);
            toast.CloseOnce();
        }
    }

    private static void Fill(MainViewModel vm)
    {
        var s = vm.Settings;
        _ = vm.RefreshAdmin(); // Beispiel: Admin-Aufgabe eingerichtet, wie nach dem Setup
        s.LastCheck = DateTime.Today.AddHours(9).AddMinutes(41);
        s.Mode = UpdateMode.Notify;
        s.History.Add(new HistoryEntry { Repo = "Gimbo-Air", Version = "1.2.0", At = DateTime.Today.AddDays(-1).AddHours(18).AddMinutes(12) });
        s.History.Add(new HistoryEntry { Repo = "Gimbo-Viewer", Version = "1.1.0", At = DateTime.Today.AddDays(-3).AddHours(10).AddMinutes(5) });

        void Set(string repo, string? have, string latest, long size, bool perMachine, params string[] news)
        {
            var item = vm.Items.First(i => i.Repo == repo);
            if (have is not null) item.Installed = new Installed(Versions.Parse(have)!, @"C:\Program Files\" + item.Name, @"C:\Program Files\" + item.Name + @"\" + item.Info.ExeNames[0], perMachine);
            item.Release = new Release(Versions.Parse(latest)!, "v" + latest, $"{repo}-Setup-v{latest}.exe", new Uri("https://github.com/"), size, null, true,
                news, item.Info.RepoUrl, DateTimeOffset.Now)
            {
                Portable = new ReleaseAsset($"{repo}-v{latest}.zip", new Uri("https://github.com/"), size * 9 / 10, null, true),
            };
            item.Settle();
        }

        var de = L.German;
        Set("Gimbo-Backup", "2.8.0", "2.9.0", 48_300_000, true,
            de ? "Sicherungen lassen sich jetzt pausieren und später fortsetzen" : "Backups can now be paused and resumed later",
            de ? "Neue Übersicht mit freiem Platz je Ziel" : "New overview with free space per target",
            de ? "Schnellerer Vergleich großer Ordner" : "Faster comparison of large folders");
        Set("Gimbo-Converter", "4.0.5", "4.1.0", 61_200_000, false,
            de ? "Bilder in AVIF umwandeln" : "Convert images to AVIF");
        Set("Gimbo-Viewer", "1.1.0", "1.2.0", 39_800_000, false,
            de ? "Diashow mit Überblendung" : "Slideshow with crossfade");
        Set("Gimbo-Wall", "3.2.1", "3.2.1", 0, true);
        Set("Gimbo-Start", "1.0.0", "1.0.0", 0, false);
        Set("Gimbo-Air", "1.2.0", "1.2.0", 0, false);
        Set("Gimbo-Updater", App.VersionText, App.VersionText, 0, true);
        Set("Gimbo-Covery", null, "1.0.2", 0, true);
        Set("Gimbo-Audioman", null, "1.0.1", 0, false);
        Set("Gimbo-Shot", null, "1.1.0", 0, false);
        Set("Gimbo-Defragger", null, "3.0.4", 0, true);
        Set("Gimbo-Locker", null, "1.1.0", 0, true);
        Set("Gimbo-Stats", null, "2.4.0", 0, false);
        Set("GUI-for-IPBan", null, "1.5.0", 0, true);
        Set("Materialmanager", null, "0.3.1", 0, false);
        Set("Steam-Art-Manager", null, "3.33.0", 0, true);
        Set("Green-Curve", null, "0.35.0", 0, true);

        // weitere Downloads wie auf GitHub
        foreach (var (repo, version, signed) in new (string, string?, bool)[]
                 {
                     ("Gimbo-Calendar", "2.34.0", false), ("Gimbo-Gallery", "2.33.1", false), ("Gimbo-Air", "1.4.0", true), ("Gimbo-Home", "1.6.3", true), ("Gimbo-Weather", "0.1.0", true),
                     ("Gimbo-Auth", "0.1.8", true), ("WiFi-Disabler", "1.2.0", false), ("Gimbo-Launcher", "2.1.10", true), ("Ephyro", "0.7.0", true),
                     ("Rainmeter-Sonder", "26.12.17", false), ("FluentBird", "1.3.2", false), ("GMod-Server-Sounds", "1.2.0", false), ("FACommands", null, false),
                 })
        {
            var e = vm.ExtraItems.First(x => x.Info.Repo == repo);
            e.Release = new ExtraRelease(version, new ReleaseAsset(repo + ".apk", new Uri("https://github.com/"), 12_000_000, null, signed), e.Info.RepoUrl);
        }

        // eine App wartet, weil sie gerade läuft
        vm.Items.First(i => i.Repo == "Gimbo-Viewer").State = ItemState.Waiting;
        vm.Items.First(i => i.Repo == "Gimbo-Backup").NewsOpen = true;
    }

    private static async Task Settle()
    {
        await Task.Delay(1000); // Aufklappen ist animiert
        await Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Immer doppelte Auflösung, unabhängig vom Bildschirm: scharf auf der Website und auf hochauflösenden Bildschirmen.</summary>
    private static void Shoot(FrameworkElement root, string file)
    {
        const double scale = 2;
        // samt Rand: darin liegt bei Karten und Menüs der Schatten
        var m = root.Margin;
        var size = new Size(root.ActualWidth + m.Left + m.Right, root.ActualHeight + m.Top + m.Bottom);
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }
}
