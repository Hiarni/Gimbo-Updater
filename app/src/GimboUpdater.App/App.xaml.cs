using System.Diagnostics;
using System.Reflection;
using System.Windows;
using GimboUpdater.App.Services;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Admin;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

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
        if (Arg(AdminBridge.RegisterArg) is { } user)
        {
            Shutdown(Try(() => AdminBridge.Register(Environment.ProcessPath!, user)));
            return;
        }
        if (args.Contains(AdminBridge.UnregisterArg))
        {
            Shutdown(Try(AdminBridge.Unregister));
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true;
            Toast.Notify(L.T("Unerwarteter Fehler", "Unexpected error"), ex.Exception.Message, error: true);
        };
        TaskScheduler.UnobservedTaskException += (_, ex) => ex.SetObserved();

        Shots = Arg("--screenshots");
        SettingsStore store;
        AppSettings settings;
        if (Shots is null)
        {
            // nach einem Update oder Sprachwechsel beendet sich die alte Fassung gerade noch
            _single = new SingleInstance(args.Contains("--restart") ? TimeSpan.FromSeconds(15) : default);
            if (!_single.IsFirst)
            {
                _single.SignalFirst();
                Shutdown();
                return;
            }
            _single.OnShow(() => Dispatcher.Invoke(() => ShowWindow()));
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
                Theme = Arg("--theme") == "light" ? ThemeChoice.Light : ThemeChoice.Dark,
            };
        }
        L.Set(settings.Language);
        Thread.CurrentThread.CurrentCulture = L.Culture;
        Thread.CurrentThread.CurrentUICulture = L.Culture;
        ApplyTheme(settings.Theme);

        Vm = new MainViewModel(store, settings, demo: Shots is not null);
        MainWindow = new MainWindow();

        if (Shots is not null)
        {
            _ = Screenshots.RunAsync(Shots);
            return;
        }

        TrayIcon = new Tray();
        Vm.Announce += (title, text) => Toast.Notify(title, text);
        Vm.Detect();
        var admin = Vm.RefreshAdmin();
        Installer.Cleanup(MainViewModel.UserDownloads);

        // still im Infobereich: Autostart und nach dem eigenen Update über die Admin-Aufgabe
        var selfUpdated = AdminBridge.ReadStatus().TryGetValue(Catalog.SelfRepo, out var st)
                          && st.Phase == AdminPhase.Installing && st.Version == VersionText && DateTime.UtcNow - st.At < TimeSpan.FromMinutes(10);
        if (selfUpdated) Toast.Notify(L.T("Gimbo Updater aktualisiert", "Gimbo Updater updated"), L.T($"Version {VersionText} läuft.", $"Version {VersionText} is running."));
        else if (!args.Contains("--tray")) ShowWindow();
        // erst wissen, ob die Admin-Aufgabe da ist, sonst würde „Automatisch“ Apps unter „Programme“ mit UAC-Abfrage installieren
        _ = FirstCheckAsync(admin);
    }

    private static async Task FirstCheckAsync(Task admin)
    {
        await admin;
        // „Aus“: keine Suche von selbst, nur „Jetzt prüfen“
        if (Vm.Settings.Mode != UpdateMode.Off) await Vm.CheckAsync(manual: false);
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
        if (!w.IsVisible) w.Show();
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Activate();
        w.Topmost = true;
        w.Topmost = false;
        w.Focus();
    }

    public static void ApplyTheme(ThemeChoice theme)
    {
#pragma warning disable WPF0001
        Current.ThemeMode = theme switch
        {
            ThemeChoice.Light => ThemeMode.Light,
            ThemeChoice.Dark => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
#pragma warning restore WPF0001
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    public static void Quit()
    {
        Exiting = true;
        Current.MainWindow?.Close();
        Current.Shutdown();
    }

    /// <summary>Neu starten (Sprache): die neue Fassung wartet, bis diese beendet ist.</summary>
    public static void Restart()
    {
        if (Environment.ProcessPath is { } exe) Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = false });
        Quit();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Shots is null) Vm?.Shutdown();
        TrayIcon?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
