using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App;

/// <summary>--screenshots &lt;Ordner&gt; [--lang en] [--theme light]: Beispieldaten, Fenster und Karte als PNG, dann Ende.</summary>
internal static class Screenshots
{
    public static async Task RunAsync(string folder)
    {
        App.Vm.SetDemo(Fill);
        var w = (MainWindow)Application.Current.MainWindow!;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = 40;
        w.Top = 40;
        w.Width = 1280;
        w.Height = 820;
        w.Show();
        await Settle();
        await Shoot(w, Path.Combine(folder, "apps.png"));
        w.ShowPage("settings");
        await Settle();
        await Shoot(w, Path.Combine(folder, "settings.png"));

        var flyout = new Flyout();
        TrayPane.Pinned = true;
        flyout.Show();
        await Settle();
        await Shoot(flyout, Path.Combine(folder, "flyout.png"));
        flyout.CloseOnce();

        var menu = new TrayMenu();
        menu.Show();
        await Settle();
        await Shoot(menu, Path.Combine(folder, "menu.png"));
        menu.CloseOnce();
        App.Quit();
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
        Set("Gimbo-Defragger", "3.0.4", "3.0.4", 0, true);
        Set("Gimbo-Air", "1.2.0", "1.2.0", 0, false);
        Set("Gimbo-Updater", "1.2.1", "1.2.1", 0, true);
        Set("Gimbo-Covery", null, "1.0.2", 0, true);
        Set("Gimbo-Bench", null, "1.3.0", 0, false);
        Set("Gimbo-Audioman", null, "1.0.1", 0, false);
        Set("Gimbo-Locker", null, "1.1.0", 0, true);
        Set("Gimbo-Stats", null, "2.4.0", 0, false);
        Set("GUI-for-IPBan", null, "1.5.0", 0, true);
        Set("Materialmanager", null, "0.3.1", 0, false);

        vm.Items.First(i => i.Repo == "Materialmanager").Portable.ShowSaved("Materialmanager-v0.3.1-Portable-win-x64.zip", true);

        // weitere Downloads wie auf GitHub
        foreach (var (repo, version, signed) in new (string, string?, bool)[]
                 {
                     ("Gimbo-Calendar", "2.34.0", false), ("Gimbo-Gallery", "2.33.1", false), ("Gimbo-Air", "1.4.0", true), ("Gimbo-Home", "1.6.3", true),
                     ("Gimbo-Auth", "0.1.8", true), ("WiFi-Disabler", "1.2.0", false), ("Gimbo-Launcher", "2.1.10", true), ("Ephyro", "0.7.0", true),
                     ("Rainmeter-Sonder", "26.12.17", false), ("GMod-Server-Sounds", "1.2.0", false), ("FACommands", null, false),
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
        await Task.Delay(400);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static Task Shoot(Window w, string file)
    {
        // immer doppelte Auflösung, unabhängig vom Bildschirm: scharf auf der Website und auf hochauflösenden Bildschirmen
        const double scale = 2;
        var root = (FrameworkElement)w.Content;
        var size = new Size(root.ActualWidth, root.ActualHeight);
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        // Hintergrund des Fensters mitmalen (Fluent malt ihn am Fenster, nicht am Inhalt)
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bg = w.Background is SolidColorBrush { Color.A: > 0 } b ? b
                : (Brush)Application.Current.FindResource("ApplicationBackgroundBrush");
            dc.DrawRectangle(bg, null, new Rect(size));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(size));
        }
        bmp.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
        return Task.CompletedTask;
    }
}
