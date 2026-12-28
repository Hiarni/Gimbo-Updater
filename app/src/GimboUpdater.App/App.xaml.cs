using System.Diagnostics;
using System.Reflection;
using System.Windows;
using GimboUpdater.App.Controls;
using GimboUpdater.App.Services;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Admin;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;
using Microsoft.Win32;

namespace GimboUpdater.App;

public partial class App : Application
{
    public static MainViewModel Vm { get; private set; } = null!;

    /// <summary>Bildschirmfoto-Modus: Ordner für die PNGs; Demodaten, nichts wird gespeichert.</summary>
    public static string? Shots { get; private set; }

    public static bool Exiting { get; private set; }
    public static Tray? TrayIcon { get; private set; }

    public static Version Version { get; } = Versions.Norm(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1, 0));
    public static string VersionText => Versions.Text(Version);

    private SingleInstance? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        string? Arg(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        // Aufgaben ohne Oberfläche: Admin-Aufgabe (läuft erhöht), Einrichten und Entfernen (aus dem Setup oder per UAC)
        if (args.Contains(AdminBridge.RunArg))
        {
            var code = Task.Run(() => AdminRunner.RunAsync(VersionText)).GetAwaiter().GetResult();
            Shutdown(code);
            return;
        }
        if (args.Contains(AdminBridge.RegisterArg))
        {
            Shutdown(Try(() => AdminBridge.Register(Environment.ProcessPath!)));
            return;
        }
        if (args.Contains(AdminBridge.UnregisterArg))
        {
            Shutdown(Try(() =>
            {
                Running.End(Environment.ProcessPath!); // beim Deinstallieren läuft das Programm meist im Infobereich
                AdminBridge.Unregister();
            }));
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true;
            if (Shots is not null) Fail(ex.Exception);
            else Toast.Notify("Error", L.T("Unerwarteter Fehler", "Unexpected error"), ex.Exception.Message);
        };
        TaskScheduler.UnobservedTaskException += (_, ex) => ex.SetObserved();

        Shots = Arg("--screenshots");
        SettingsStore store;
        AppSettings settings;
        if (Shots is null)
        {
            // nach einem Update oder Sprachwechsel beendet sich die alte Fassung gerade noch
            _single = new SingleInstance(args.Contains("--restart") ? TimeSpan.FromSeconds(15) : default);
            // auch als zweiter Start: gerade dann läuft oft noch die portable Fassung, die der Eintrag startet
            if (!Program.Portable && AdminBridge.ExeIsProtected(Environment.ProcessPath!)) Autostart.TakeOver();
            if (!_single.IsFirst)
            {
                _single.SignalFirst();
                Shutdown();
                return;
            }
            _single.OnShow(() => Dispatcher.BeginInvoke(() =>
            {
                if (!Exiting) ShowWindow();
            }));
            store = new SettingsStore();
            var first = !File.Exists(store.File);
            settings = store.Load();
            // beim ersten Start gleich mit Windows starten: ein Updater, der nicht läuft, findet nichts (abschaltbar)
            if (first) Autostart.Set(true);
        }
        else
        {
            Directory.CreateDirectory(Shots);
            store = new SettingsStore(Path.Combine(Path.GetTempPath(), "gimbo-updater-shots-" + Guid.NewGuid().ToString("N")[..6]));
            settings = new AppSettings
            {
                Language = Arg("--lang") == "en" ? UiLanguage.English : UiLanguage.German,
                Theme = Enum.TryParse<ThemeChoice>(Arg("--theme"), true, out var theme) ? theme : ThemeChoice.Dark,
            };
        }
        L.Set(settings.Language);
        Thread.CurrentThread.CurrentCulture = L.Culture;
        Thread.CurrentThread.CurrentUICulture = L.Culture;
        Design.Apply(Design.For(settings.Theme));
        SystemEvents.UserPreferenceChanged += OnWindowsChanged;

        Vm = new MainViewModel(store, settings, demo: Shots is not null);
        MainWindow = new MainWindow();

        if (Shots is not null)
        {
            _ = ShootAsync(Shots);
            return;
        }

        TrayIcon = new Tray();
        Vm.Announce += Toast.Notify;
        Vm.Detect();
        var admin = Vm.RefreshAdmin();
        Installer.Cleanup(MainViewModel.UserDownloads);

        // still im Infobereich: Autostart und nach dem eigenen Update über die Admin-Aufgabe
        // (nur der Start des Wächters mit --tray; ein Klick aufs Symbol kurz danach soll das Fenster zeigen)
        AdminBridge.ReadStatus().TryGetValue(Catalog.SelfRepo, out var st);
        if (AdminBridge.SelfUpdateFailed(st, Version, DateTime.UtcNow)) Vm.SelfUpdateFailed(st!);
        var selfUpdated = args.Contains("--tray") && st is not null
                          && st.Phase == AdminPhase.Installing && st.Version == VersionText && DateTime.UtcNow - st.At < TimeSpan.FromMinutes(10);
        if (selfUpdated && settings.Notify) Toast.Notify("Ok", L.T("Gimbo Updater aktualisiert", "Gimbo Updater updated"), L.T($"Version {VersionText} läuft.", $"Version {VersionText} is running."));
        if (!args.Contains("--tray")) ShowWindow();
        // erst wissen, ob die Admin-Aufgabe da ist, sonst würde „Automatisch“ Apps unter „Programme“ mit UAC-Abfrage installieren
        _ = FirstCheckAsync(admin);
    }

    /// <summary>Fehler im Fotomodus nicht verschlucken: ausgeben und mit 1 beenden, sonst hängt der Bau auf GitHub.</summary>
    private static async Task ShootAsync(string folder)
    {
        try
        {
            await Screenshots.RunAsync(folder);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static void Fail(Exception ex)
    {
        Console.Error.WriteLine(ex);
        Environment.Exit(1);
    }

    private static async Task FirstCheckAsync(Task admin)
    {
        await admin;
        // „Aus“: keine Suche von selbst, nur „Jetzt prüfen“
        if (Vm.Settings.Mode != UpdateMode.Off) await Vm.CheckAsync();
    }

    private static int Try(Action a)
    {
        try
        {
            a();
            return 0;
        }
        catch (Exception ex)
        {
            Trace.WriteLine(ex);
            return 1;
        }
    }

    public static void ShowWindow(string? page = null)
    {
        if (Current.MainWindow is not MainWindow w) return;
        if (page is not null) w.ShowPage(page);
        if (!w.IsVisible)
        {
            w.EnsureOnScreen();
            w.ShowPainted();
        }
        if (w.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(w); // war es maximiert, wird es das wieder
        w.Activate();
        w.Topmost = true;
        w.Topmost = false;
        w.Focus();
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    public static void Quit()
    {
        Exiting = true;
        (Current as App)?._single?.StopListening(); // ein neuer Start wartet ab jetzt auf das Ende, statt sich auf dieses Fenster zu verlassen
        Current.MainWindow?.Close();
        Current.Shutdown();
    }

    /// <summary>Neu starten (Sprache): die neue Fassung wartet, bis diese beendet ist.</summary>
    public static void Restart()
    {
        if (Environment.ProcessPath is { } exe) Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = false });
        Quit();
    }

    /// <summary>Windows hat zwischen Hell und Dunkel gewechselt; die Meldung kommt auf einem fremden Thread.</summary>
    private void OnWindowsChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (!Exiting && Vm.Settings.Theme == ThemeChoice.System && Design.For(ThemeChoice.System) is var look && look != Design.Current) Design.Apply(look);
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnWindowsChanged; // statisch: hielte sonst die App fest
        if (Shots is null) Vm?.Shutdown();
        TrayIcon?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
