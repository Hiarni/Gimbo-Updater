using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboUpdater.App.Services;
using GimboUpdater.Core.Admin;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.ViewModels;

/// <summary>Alles, was Fenster, Karte am Infobereich und Menü zeigen: Liste der Apps, Prüfen, Installieren, Einstellungen.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly SettingsStore _store;
    private readonly HttpClient _http;
    private readonly ReleaseClient _client;
    private readonly SemaphoreSlim _installLock = new(1, 1);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly bool _demo;

    public MainViewModel(SettingsStore store, AppSettings settings, bool demo = false)
    {
        _store = store;
        Settings = settings;
        _demo = demo;
        _http = ReleaseClient.CreateHttp(App.VersionText);
        _client = new ReleaseClient(_http, demo ? null : store.LoadCache());
        Items = Catalog.All.Select(a => new AppItem(this, a, _http)).ToList();
        var extras = Extras.All.Select(e => new ExtraItem(_http, e)).ToList();
        ExtrasAndroid = extras.Where(e => e.Info.Group == ExtraGroup.Android).ToList();
        ExtrasTv = extras.Where(e => e.Info.Group == ExtraGroup.Tv).ToList();
        ExtrasMore = extras.Where(e => e.Info.Group == ExtraGroup.Extension).ToList();
        ExtraItems = extras;
        foreach (var i in Items) i.PropertyChanged += OnItemChanged;
        Self = Items.First(i => i.Info.IsSelf);
        if (!demo)
        {
            _timer.Tick += async (_, _) =>
            {
                // nicht überlappen: hängt eine Installation, stapeln sich sonst jede Minute neue Aufträge dahinter
                if (_ticking) return;
                _ticking = true;
                try
                {
                    await TickAsync();
                }
                finally
                {
                    _ticking = false;
                }
            };
            _timer.Start();
        }
    }

    private bool _ticking;

    /// <summary>GitHub-Limit: erst ab dieser Zeit wieder von selbst prüfen.</summary>
    private DateTimeOffset? _limitUntil;

    public AppSettings Settings { get; }
    public List<AppItem> Items { get; }
    public AppItem Self { get; }

    public ObservableCollection<AppItem> Updates { get; } = [];
    public ObservableCollection<AppItem> Current { get; } = [];
    public ObservableCollection<AppItem> Available { get; } = [];

    /// <summary>Rechte Spalte: alles andere zum Herunterladen, nach Gerät.</summary>
    public IReadOnlyList<ExtraItem> ExtraItems { get; }
    public IReadOnlyList<ExtraItem> ExtrasAndroid { get; }
    public IReadOnlyList<ExtraItem> ExtrasTv { get; }
    public IReadOnlyList<ExtraItem> ExtrasMore { get; }

    /// <summary>Für die Karte am Infobereich: die letzten Installationen.</summary>
    public ObservableCollection<HistoryRow> Recent { get; } = [];

    /// <summary>Neue Updates zum Melden (Titel, Text).</summary>
    public event Action<string, string>? Announce;

    [ObservableProperty]
    private bool _isChecking;

    [ObservableProperty]
    private string? _checkError;

    public string VersionText => App.VersionText;

    // ---------- Zusammenfassung für Kopf, Karte und Symbol

    public int UpdateCount => Updates.Count(i => i.State is ItemState.Update or ItemState.Waiting or ItemState.Failed);
    public int InstalledCount => Items.Count(i => i.IsInstalled);
    public int AvailableCount => Available.Count;
    public bool HasUpdates => UpdateCount > 0;
    public AppItem? Busy => Items.FirstOrDefault(i => i.IsBusy);

    public string Headline => Busy is { } b
        ? (b.State == ItemState.Installing ? L.T($"{b.Name} wird installiert", $"Installing {b.Name}") : L.T($"{b.Name} wird geladen", $"Downloading {b.Name}"))
        : IsChecking ? L.T("Sucht nach Updates …", "Checking for updates …")
        : UpdateCount switch
        {
            0 => L.T("Alles aktuell", "Everything up to date"),
            1 => L.T("1 Update verfügbar", "1 update available"),
            var n => L.T($"{n} Updates verfügbar", $"{n} updates available"),
        };

    public string StatusLine
    {
        get
        {
            var mode = Settings.Mode switch
            {
                UpdateMode.Auto => L.T("Automatisch", "Automatic"),
                UpdateMode.Notify => L.T("Nur Hinweis", "Notify only"),
                _ => L.T("Suche aus", "Checking off"),
            };
            if (CheckError is { Length: > 0 } err) return mode + " · " + err;
            return Settings.LastCheck is { } t ? mode + " · " + L.T($"geprüft um {t:HH:mm}", $"checked at {t:HH:mm}") : mode;
        }
    }

    public string PageSub
    {
        get
        {
            var s = Settings.LastCheck is { } t ? L.T($"Zuletzt geprüft {When(t)}", $"Last checked {When(t)}") : L.T("Noch nicht geprüft", "Not checked yet");
            if (Settings.Mode != UpdateMode.Off && Settings.LastCheck is { } last)
                s += L.T($" · nächste Prüfung um {last.AddHours(Settings.CheckHours):HH:mm}", $" · next check at {last.AddHours(Settings.CheckHours):HH:mm}");
            return s;
        }
    }

    public string InstalledSummary => L.T($"{InstalledCount} Gimbo-Apps installiert", $"{InstalledCount} Gimbo apps installed");
    public string AvailableSummary => AvailableCount == 0 ? L.T("alle Gimbo-Apps für Windows sind da", "you have every Gimbo app for Windows")
        : L.T($"{AvailableCount} weitere zum Installieren", $"{AvailableCount} more to install");

    /// <summary>Punkt-Farbe: Akzent bei Updates, Blau bei Arbeit, Grau sonst.</summary>
    public string DotKind => Busy is not null || IsChecking ? "Info" : HasUpdates ? "New" : CheckError is { Length: > 0 } ? "Warn" : "Ok";

    public static string When(DateTime t) => t.Date == DateTime.Today ? L.T($"heute {t:HH:mm}", $"today {t:HH:mm}")
        : t.Date == DateTime.Today.AddDays(-1) ? L.T($"gestern {t:HH:mm}", $"yesterday {t:HH:mm}")
        : t.ToString("g", L.Culture);

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppItem.State) or nameof(AppItem.ProgressText)) Summary();
    }

    public void Summary()
    {
        foreach (var p in new[]
                 {
                     nameof(UpdateCount), nameof(InstalledCount), nameof(AvailableCount), nameof(HasUpdates), nameof(Busy), nameof(Headline),
                     nameof(StatusLine), nameof(PageSub), nameof(InstalledSummary), nameof(AvailableSummary), nameof(DotKind),
                 })
            OnPropertyChanged(p);
        SummaryChanged?.Invoke();
    }

    public event Action? SummaryChanged;

    partial void OnIsCheckingChanged(bool value) => Summary();
    partial void OnCheckErrorChanged(string? value) => Summary();

    /// <summary>Gruppen neu ordnen: Updates (auch laufende Arbeit), installiert und aktuell, nicht installiert.</summary>
    public void Regroup()
    {
        Sync(Updates, Items.Where(i => i.IsInstalled && (i.HasUpdate || i.IsBusy || i.State == ItemState.Failed) && !Skipped(i)));
        Sync(Current, Items.Where(i => i.IsInstalled && !Updates.Contains(i)));
        Sync(Available, Items.Where(i => !i.IsInstalled && !i.Info.IsSelf && Settings.ShowAvailable));
        Recent.Clear();
        foreach (var h in Settings.History.Take(3))
            if (Catalog.Find(h.Repo) is { } a) Recent.Add(new HistoryRow(a.Name + " " + h.Version, (h.Ok ? L.T("aktualisiert · ", "updated · ") : L.T("fehlgeschlagen · ", "failed · ")) + When(h.At), h.Ok));
        Summary();
    }

    private bool Skipped(AppItem i) => i.State is ItemState.Update && i.Release is { } r
                                       && Settings.Apps.TryGetValue(i.Repo, out var o) && (o.SkipVersion == r.VersionText || o.Policy == AppPolicy.Ignore);

    private static void Sync(ObservableCollection<AppItem> target, IEnumerable<AppItem> wanted)
    {
        var list = wanted.ToList();
        for (var i = target.Count - 1; i >= 0; i--)
            if (!list.Contains(target[i])) target.RemoveAt(i);
        for (var i = 0; i < list.Count; i++)
        {
            var at = target.IndexOf(list[i]);
            if (at < 0) target.Insert(i, list[i]);
            else if (at != i) target.Move(at, i);
        }
    }

    // ---------- Erkennen und Prüfen

    public void Detect()
    {
        foreach (var i in Items)
        {
            i.Installed = Detector.Find(i.Info);
            i.Settle(i.State == ItemState.Waiting);
        }
        Regroup();
    }

    private async Task TickAsync()
    {
        // wartende Apps: geschlossen? dann jetzt installieren
        foreach (var i in Items.Where(i => i.State == ItemState.Waiting).ToList())
        {
            if (!i.UserWait && !Quiet(i)) i.Settle(); // ohne Admin-Aufgabe nicht von selbst mit UAC: zurück zum Klicken
            else if (!Running.Is(i.Info, i.Installed) && (i.RetryAt is null || DateTime.Now >= i.RetryAt)) await InstallAsync(i, force: false, automatic: true);
        }
        if (Settings.Mode == UpdateMode.Off || IsChecking || _limitUntil > DateTimeOffset.Now) return;
        if (Settings.LastCheck is null || DateTime.Now - Settings.LastCheck.Value >= TimeSpan.FromHours(Settings.CheckHours))
            await CheckAsync();
    }

    [RelayCommand]
    private Task Check() => CheckAsync();

    public async Task CheckAsync()
    {
        if (IsChecking || _demo) return;
        IsChecking = true;
        CheckError = null;
        try
        {
            // Registry lesen geht schnell: neu Installiertes oder Entferntes gleich mitnehmen
            foreach (var i in Items.Where(i => !i.IsBusy)) i.Installed = Detector.Find(i.Info);
            var targets = Items.Where(i => i.IsInstalled || Settings.ShowAvailable).ToList();
            string? limit = null;
            int offline = 0;
            // einige zugleich statt nacheinander: sonst steht ein Update erst nach vielen Sekunden oben
            using var gate = new SemaphoreSlim(6);
            await Task.WhenAll(targets.Select(LoadApp));
            // weitere Downloads nur, wenn sie gezeigt werden; unveränderte Releases kosten dank Atom-Liste keine API-Abfrage (ReleaseClient)
            if (limit is null && offline < targets.Count && Settings.ShowAvailable) await Task.WhenAll(ExtraItems.Select(LoadExtra));

            async Task LoadApp(AppItem i)
            {
                await gate.WaitAsync();
                try
                {
                    if (limit is not null) return;
                    i.Release = await _client.LatestAsync(i.Info);
                    i.Error = null;
                }
                catch (ReleaseException ex) when (ex.Kind == ReleaseError.RateLimit)
                {
                    limit = LimitReached(ex);
                    return;
                }
                catch (ReleaseException ex)
                {
                    if (ex.Kind == ReleaseError.Offline) offline++;
                    i.Error = ex.Kind == ReleaseError.NotFound ? L.T("noch kein Release", "no release yet") : L.T("nicht erreichbar", "not reachable");
                }
                finally
                {
                    gate.Release();
                }
                if (!i.IsBusy) i.Settle(i.State == ItemState.Waiting);
                if (i.HasUpdate != Updates.Contains(i)) Regroup(); // gleich nach oben, nicht erst am Ende der Suche
            }

            async Task LoadExtra(ExtraItem e)
            {
                await gate.WaitAsync();
                try
                {
                    if (limit is null) e.Release = await _client.LatestAsync(e.Info);
                }
                catch (ReleaseException ex) when (ex.Kind == ReleaseError.RateLimit)
                {
                    limit = LimitReached(ex);
                }
                catch (ReleaseException)
                {
                    // fehlt einer, bleibt seine Zeile ohne Version; die Windows-Apps zählen mehr
                }
                finally
                {
                    gate.Release();
                }
            }

            CheckError = limit ?? (offline > 0 && offline == targets.Count ? L.T("keine Verbindung zu GitHub", "no connection to GitHub") : null);
            // offline oder im Limit: der Zeitgeber versucht es in einer Minute wieder, gespeichert wird erst bei Erfolg
            if (CheckError is null)
            {
                _limitUntil = null;
                Settings.LastCheck = DateTime.Now;
                _store.SaveCache(_client.Cache);
                Save();
            }
        }
        finally
        {
            IsChecking = false;
            Regroup();
        }
        AnnounceNew();
        if (Settings.Mode == UpdateMode.Auto || Items.Any(i => Settings.Effective(i.Repo) == UpdateMode.Auto)) await AutoInstallAsync();
    }

    /// <summary>GitHub-Limit merken (vorher nicht jede Minute neu fragen) und als Text melden.</summary>
    private string LimitReached(ReleaseException ex)
    {
        _limitUntil = ex.RetryAt;
        return ex.RetryAt is { } at ? L.T($"GitHub-Limit, wieder ab {at.ToLocalTime():HH:mm}", $"GitHub limit, again from {at.ToLocalTime():HH:mm}") : L.T("GitHub-Limit erreicht", "GitHub limit reached");
    }

    /// <summary>Jede neue Version nur einmal melden.</summary>
    private void AnnounceNew()
    {
        var fresh = Updates.Where(i => i.Release is { } r && Settings.Effective(i.Repo) != UpdateMode.Off && Settings.Notified.Add(i.Repo + "@" + r.VersionText)).ToList();
        if (fresh.Count == 0) return;
        Save();
        if (!Settings.Notify) return;
        var auto = fresh.All(i => Settings.Effective(i.Repo) == UpdateMode.Auto && i.Release!.Signed && Quiet(i));
        var title = fresh.Count == 1 ? L.T($"Update für {fresh[0].Name}", $"Update for {fresh[0].Name}") : L.T($"{fresh.Count} Updates für Gimbo-Apps", $"{fresh.Count} updates for Gimbo apps");
        var text = string.Join(" · ", fresh.Select(i => i.Name.Replace("Gimbo ", "") + " " + i.Release!.VersionText));
        if (auto) text += L.T(" · wird automatisch installiert", " · installs automatically");
        Announce?.Invoke(title, text);
    }

    /// <summary>Automatisch nie mit UAC-Abfrage: ohne Admin-Aufgabe bleiben Apps unter „Programme“ zum Klicken stehen.</summary>
    private bool Quiet(AppItem i) => AdminReady || i.Installed is not { PerMachine: true };

    private async Task AutoInstallAsync()
    {
        foreach (var i in Updates.ToList())
        {
            if (Settings.Effective(i.Repo) != UpdateMode.Auto || i.Release is not { Signed: true } r || Skipped(i) || i.IsBusy || !Quiet(i)) continue;
            if (i.Info.IsSelf) continue; // das Programm selbst zuletzt
            await InstallAsync(i, force: false, automatic: true);
        }
        if (Settings.Effective(Self.Repo) == UpdateMode.Auto && Self.HasUpdate && Self.Release!.Signed && !Self.IsBusy && Busy is null && Quiet(Self))
            await InstallAsync(Self, force: true, automatic: true);
    }

    // ---------- Installieren

    [RelayCommand]
    private async Task UpdateAll()
    {
        foreach (var i in Updates.Where(i => i.State is ItemState.Update or ItemState.Waiting or ItemState.Failed && i.HasUpdate && !i.Info.IsSelf).ToList())
            await InstallAsync(i, force: true);
        if (Self.HasUpdate) await InstallAsync(Self, force: true);
    }

    /// <summary>Update einer installierten App. Ohne <paramref name="force"/> wartet sie, solange die App läuft.</summary>
    public async Task InstallAsync(AppItem item, bool force, bool automatic = false)
    {
        if (item.Installed is not { } inst || item.Release is not { } release || item.IsBusy || _demo) return;
        var running = Running.Is(item.Info, inst);
        var userWait = !automatic || item.UserWait;
        if (running && !force && !item.Info.IsSelf)
        {
            item.State = ItemState.Waiting;
            item.UserWait = userWait;
            item.RetryAt = null; // läuft hier: nach dem Schließen gleich, nicht erst nach der Pause für fremde Sitzungen
            Regroup();
            return;
        }
        await _installLock.WaitAsync();
        try
        {
            // inzwischen schon erledigt (zweiter Klick, Zeitgeber)?
            if (item.IsBusy || automatic && item.RetryAt > DateTime.Now) return;
            if (Detector.Find(item.Info) is { } fresh && fresh.Version >= release.Version)
            {
                item.Installed = fresh;
                item.Settle();
                return;
            }
            item.Error = null;
            item.RestartAfter = running && !item.Info.IsSelf;
            var viaTask = inst.PerMachine && AdminReady;
            if (viaTask && running && !item.Info.IsSelf)
            {
                // die Aufgabe (SYSTEM, andere Sitzung) erreicht die Fenster der App nicht: hier höflich schließen;
                // will sie nicht (z. B. ungespeicherte Arbeit), wartet das Update, bis sie zu ist
                item.State = ItemState.Installing;
                item.ProgressText = L.T($"{item.Name} wird geschlossen …", $"closing {item.Name} …");
                if (await Task.Run(() => Running.Close(item.Info, inst, TimeSpan.FromSeconds(15)))) await ViaTaskAsync(item);
                else
                {
                    item.State = ItemState.Waiting;
                    item.RetryAt = null;
                }
            }
            else if (viaTask) await ViaTaskAsync(item);
            else await DirectAsync(item, release, elevate: inst.PerMachine);
            // eigenes Update: das Setup ersetzt gleich dieses Programm. Über die Aufgabe beendet es sich selbst (das Setup als SYSTEM
            // erreicht es nicht), der Wächter startet danach die neue Fassung; per UAC schließt und startet das Setup es selbst.
            if (item.Info.IsSelf && item.State == ItemState.Installing && item.Error is null)
            {
                if (viaTask)
                {
                    RestartWhenInstalled(item.Info, release.VersionText);
                    App.Quit();
                }
                return;
            }
            item.Installed = Detector.Find(item.Info);
            var ok = item.Installed is { } now && now.Version >= release.Version;
            if (ok)
            {
                if (item.RestartAfter) item.OpenCommand.Execute(null);
                item.Settle(done: true);
            }
            else if (item.State != ItemState.Waiting)
            {
                item.State = ItemState.Failed;
                item.Error ??= L.T("Update nicht übernommen", "Update did not apply");
            }
            if (item.State != ItemState.Waiting)
            {
                Settings.AddHistory(item.Repo, release.VersionText, ok);
                Save();
            }
            if (automatic && Settings.Notify && ok)
                Announce?.Invoke(L.T($"{item.Name} aktualisiert", $"{item.Name} updated"), L.T($"Version {release.VersionText} ist installiert.", $"Version {release.VersionText} is installed."));
        }
        catch (OperationCanceledException)
        {
            item.State = ItemState.Update;
        }
        catch (Exception ex)
        {
            item.State = ItemState.Failed;
            item.Error = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } ? L.T("Adminrechte abgelehnt", "Administrator rights declined") : ex.Message;
        }
        finally
        {
            item.Cancel = null;
            item.UserWait = item.State == ItemState.Waiting && userWait;
            item.Refresh();
            _installLock.Release();
            Regroup();
        }
    }

    /// <summary>Ohne Admin-Aufgabe: selbst laden und prüfen, still installieren (bei „Programme“ mit UAC-Abfrage).</summary>
    private async Task DirectAsync(AppItem item, Release release, bool elevate)
    {
        item.Cancel = new CancellationTokenSource();
        item.ProgressText = "";
        item.State = ItemState.Downloading;
        var setup = await Installer.DownloadAsync(_http, item.Info, release, UserDownloads,
            new Progress<(long Done, long Total)>(p => SetProgress(item, p.Done, p.Total)), item.Cancel.Token);
        item.Cancel = null;
        item.ProgressText = "";
        item.State = ItemState.Installing;
        // mit UAC (Programme): Datei bis zum Start gesperrt, Zeitlimit wie beim stillen Setup
        var code = await Installer.RunSilentAsync(item.Info, release, setup, item.Info.IsSelf && elevate ? "/SELFUPDATE=1" : "", elevate);
        if (code != 0) item.Error = L.T($"Setup meldet Fehler {code}", $"Setup reported error {code}");
    }

    /// <summary>
    /// Eigenes Update über die Admin-Aufgabe: das Setup läuft als SYSTEM und kann die Oberfläche nicht im Konto des Benutzers
    /// neu starten. Das übernimmt ein kleiner Wächter außerhalb des Programmordners (das Setup beendet alles darin): sobald
    /// die neue Version eingetragen ist, startet er sie im Infobereich; nach 20 Minuten gibt er auf.
    /// </summary>
    private static void RestartWhenInstalled(AppInfo self, string version)
    {
        if (Environment.ProcessPath is not { } exe) return;
        static string Q(string s) => "'" + s.Replace("'", "''") + "'";
        // klappt das Update nicht, startet nach 10 Minuten wieder die alte Fassung; nie eine zweite in derselben Sitzung
        var script = $"$k={Q(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + self.UninstallKey)}; $end=(Get-Date).AddMinutes(10); " +
                     "while ((Get-Date) -lt $end) { Start-Sleep -Seconds 3; " +
                     $"if ((Get-ItemProperty -LiteralPath $k -ErrorAction SilentlyContinue).DisplayVersion -eq {Q(version)}) {{ Start-Sleep -Seconds 5; break }} }} " +
                     "$me=(Get-Process -Id $PID).SessionId; " +
                     $"if (-not (Get-Process -Name {Q(Path.GetFileNameWithoutExtension(exe))} -ErrorAction SilentlyContinue | Where-Object SessionId -eq $me)) " +
                     $"{{ Start-Process -FilePath {Q(exe)} -ArgumentList '--tray' }}";
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe")) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden", "-Command", script }) psi.ArgumentList.Add(a);
        try
        {
            Process.Start(psi)?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // dann startet die neue Fassung erst mit der nächsten Anmeldung
        }
    }

    /// <summary>Mit der Admin-Aufgabe: Auftrag ablegen, Aufgabe starten, ihren Stand verfolgen.</summary>
    private async Task ViaTaskAsync(AppItem item)
    {
        var since = DateTime.UtcNow;
        item.State = ItemState.Downloading;
        item.ProgressText = L.T("wartet auf die Admin-Aufgabe …", "waiting for the admin task …");
        AdminBridge.Request(new AdminRequest { Apps = [item.Repo] });
        if (!await Task.Run(AdminBridge.Run))
        {
            AdminReady = false;
            throw new InvalidOperationException(L.T("Die Admin-Aufgabe ließ sich nicht starten. Unter Einstellungen neu einrichten.", "The admin task could not be started. Set it up again under Settings."));
        }
        var stop = DateTime.UtcNow.AddMinutes(30);
        var acceptBy = DateTime.UtcNow.AddMinutes(3);
        while (DateTime.UtcNow < stop)
        {
            await Task.Delay(500);
            var status = AdminBridge.ReadStatus();
            if (!status.TryGetValue(item.Repo, out var s) || s.At < since)
            {
                // arbeitet die Aufgabe noch an anderem (schreibt sie für irgendeine App), läuft die Frist neu
                if (status.Values.Where(x => x.At >= since).Select(x => x.At).DefaultIfEmpty().Max() is var last && last > since)
                    acceptBy = new[] { acceptBy, last.AddMinutes(3) }.Max();
                if (DateTime.UtcNow < acceptBy) continue;
                // läuft sie, steckt sie in einem langen Setup für jemand anderen: dann kommt der Auftrag danach dran
                if (await Task.Run(AdminBridge.TaskRunning))
                {
                    acceptBy = DateTime.UtcNow.AddMinutes(1);
                    continue;
                }
                // nicht einmal angenommen: Aufgabe aus einer alten Einrichtung oder Ordner nicht gesichert. Knopf zum Einrichten zeigen.
                AdminReady = false;
                item.Error = L.T("Die Admin-Aufgabe nimmt keine Aufträge an. Unter Einstellungen neu einrichten.", "The admin task does not accept requests. Set it up again under Settings.");
                return;
            }
            switch (s.Phase)
            {
                case AdminPhase.Downloading:
                    item.State = ItemState.Downloading;
                    SetProgress(item, s.Done, s.Total);
                    break;
                case AdminPhase.Installing:
                    item.ProgressText = "";
                    item.State = ItemState.Installing;
                    if (item.Info.IsSelf) return; // das Setup beendet dieses Programm gleich
                    break;
                case AdminPhase.Waiting:
                    item.State = ItemState.Waiting;
                    // die Aufgabe sieht die App laufen, diese Oberfläche nicht: in einer anderen Sitzung. Nicht jede Minute fragen.
                    if (!Running.Is(item.Info, item.Installed)) item.RetryAt = DateTime.Now.AddMinutes(30);
                    return;
                case AdminPhase.Failed:
                    item.Error = s.Message;
                    return;
                case AdminPhase.Done or AdminPhase.Current:
                    return;
            }
        }
        item.Error = L.T("Die Admin-Aufgabe hat nicht geantwortet", "The admin task did not answer");
    }

    private static void SetProgress(AppItem item, long done, long total)
    {
        item.Progress = total > 0 ? (double)done / total : 0;
        item.ProgressText = total > 0
            ? L.T($"wird geladen · {Installer.SizeText(done)} von {Installer.SizeText(total)} · {item.Progress:P0}", $"downloading · {Installer.SizeText(done)} of {Installer.SizeText(total)} · {item.Progress:P0}")
            : L.T($"wird geladen · {Installer.SizeText(done)}", $"downloading · {Installer.SizeText(done)}");
    }

    /// <summary>Neue App: Setup mit Fenstern, damit man Ordner und Optionen selbst wählt.</summary>
    public async Task InstallNewAsync(AppItem item)
    {
        if (item.Release is not { } release || item.IsBusy || _demo) return;
        await _installLock.WaitAsync();
        try
        {
            item.Error = null;
            item.Cancel = new CancellationTokenSource();
            item.ProgressText = "";
            item.State = ItemState.Downloading;
            var setup = await Installer.DownloadAsync(_http, item.Info, release, UserDownloads,
                new Progress<(long Done, long Total)>(p => SetProgress(item, p.Done, p.Total)), item.Cancel.Token);
            item.Cancel = null;
            item.ProgressText = "";
            item.State = ItemState.Installing;
            await Installer.RunInteractiveAsync(release, setup);
            item.Installed = Detector.Find(item.Info);
            item.Settle(done: true);
        }
        catch (OperationCanceledException)
        {
            item.Settle(done: true);
        }
        catch (Exception ex)
        {
            item.State = ItemState.Failed;
            item.Error = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } ? L.T("abgebrochen", "cancelled") : ex.Message;
        }
        finally
        {
            item.Cancel = null;
            item.Refresh();
            _installLock.Release();
            Regroup();
        }
    }

    public static string UserDownloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gimbo Updater", "downloads");

    // ---------- Einstellungen je App (Menü „…“)

    public void SetPolicy(AppItem item, AppPolicy policy)
    {
        Settings.For(item.Repo).Policy = policy;
        Save();
        Regroup();
        if (policy == AppPolicy.Auto) _ = AutoInstallAsync();
    }

    public void Skip(AppItem item)
    {
        if (item.Release is null) return;
        Settings.For(item.Repo).SkipVersion = item.Release.VersionText;
        Save();
        Regroup();
    }

    // ---------- Einstellungen

    public UpdateMode Mode
    {
        get => Settings.Mode;
        set
        {
            if (Settings.Mode == value) return;
            Settings.Mode = value;
            Save();
            OnPropertyChanged();
            Summary();
            if (value == UpdateMode.Auto) _ = AutoInstallAsync();
        }
    }

    public IReadOnlyList<Choice> HourChoices { get; } = AppSettings.HourChoices
        .Select(h => new Choice(h == 1 ? L.T("jede Stunde", "every hour") : h == 24 ? L.T("einmal am Tag", "once a day") : L.T($"alle {h} Stunden", $"every {h} hours"), h)).ToList();

    public int CheckHours
    {
        get => Settings.CheckHours;
        set
        {
            Settings.CheckHours = value;
            Save();
            OnPropertyChanged();
            Summary();
        }
    }

    public bool Notify
    {
        get => Settings.Notify;
        set
        {
            Settings.Notify = value;
            Save();
            OnPropertyChanged();
        }
    }

    public bool ShowAvailable
    {
        get => Settings.ShowAvailable;
        set
        {
            Settings.ShowAvailable = value;
            Save();
            OnPropertyChanged();
            Regroup();
            // eingeschaltet: die neuen Einträge gleich mit Version zeigen, nicht erst bei der nächsten geplanten Suche
            if (value && !_demo) CheckCommand.Execute(null);
        }
    }

    public bool Autostart
    {
        get => _demo || Services.Autostart.IsOn;
        set
        {
            Services.Autostart.Set(value);
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<Choice> ThemeChoices { get; } =
    [
        new(L.T("wie Windows", "like Windows"), ThemeChoice.System),
        new(L.T("Hell", "Light"), ThemeChoice.Light),
        new(L.T("Dunkel", "Dark"), ThemeChoice.Dark),
    ];

    public ThemeChoice Theme
    {
        get => Settings.Theme;
        set
        {
            Settings.Theme = value;
            Save();
            App.ApplyTheme(value);
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<Choice> LanguageChoices { get; } =
    [
        new(L.T("wie Windows", "like Windows"), UiLanguage.Auto),
        new("Deutsch", UiLanguage.German),
        new("English", UiLanguage.English),
    ];

    public UiLanguage Language
    {
        get => Settings.Language;
        set
        {
            if (Settings.Language == value) return;
            Settings.Language = value;
            Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(LanguageHint));
        }
    }

    public bool LanguageHint => Settings.Language switch
    {
        UiLanguage.German => !L.German,
        UiLanguage.English => L.German,
        _ => L.German != L.Detect(),
    };

    [RelayCommand]
    private static void Restart() => App.Restart();

    // ---------- Admin-Aufgabe

    [ObservableProperty, NotifyPropertyChangedFor(nameof(AdminText))]
    private bool _adminReady;

    /// <summary>Nur die installierte Fassung: die Aufgabe schreibt ihren Stand in deren Ordner, eine andere Kopie sähe ihn nie.</summary>
    public bool AdminPossible => _demo || (!Program.Portable && Environment.ProcessPath is { } exe && AdminBridge.ExeIsProtected(exe)
                                           && Self.Installed?.Folder is { Length: > 0 } dir
                                           && string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetDirectoryName(Path.GetFullPath(exe)), StringComparison.OrdinalIgnoreCase));

    public string AdminText => AdminReady
        ? L.T("eingerichtet · Apps unter „Programme“ ohne Nachfrage aktualisieren", "set up · update apps under “Program Files” without asking")
        : AdminPossible
            ? L.T("nicht eingerichtet · Windows fragt bei jedem Update nach Adminrechten", "not set up · Windows asks for administrator rights on every update")
            : L.T("nur mit installiertem Gimbo Updater (Setup)", "only with Gimbo Updater installed (setup)");

    public async Task RefreshAdmin()
    {
        if (_demo)
        {
            AdminReady = true;
            return;
        }
        AdminReady = AdminPossible && await Task.Run(AdminBridge.IsRegistered);
    }

    [RelayCommand]
    private async Task SetupAdmin()
    {
        if (Environment.ProcessPath is not { } exe || !AdminPossible) return;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, AdminBridge.RegisterArg) { UseShellExecute = true, Verb = "runas" });
            if (p is not null) await p.WaitForExitAsync();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // UAC abgelehnt
        }
        await RefreshAdmin();
    }

    // ---------- Programm selbst

    public IReadOnlyList<Changelog.Entry> Changes { get; } = Changelog.Load(L.German);
    public Changelog.Entry? LatestChange => Changes.FirstOrDefault();

    /// <summary>Vorschau der neuesten Version; hat sie nur Fehlerbehebungen, die erste davon (wie im Fenster „Was ist neu“).</summary>
    public string LatestPreview => LatestChange is { } e ? e.Points.FirstOrDefault() ?? e.Fixes.FirstOrDefault() ?? "" : "";
    public string AllChangesText => Changes.Count == 1 ? L.T("Alle Neuerungen anzeigen …", "Show everything new …")
        : L.T($"Alle {Changes.Count} Versionen anzeigen …", $"Show all {Changes.Count} versions …");

    public void Save()
    {
        if (_demo) return;
        try { _store.Save(Settings); } catch (IOException) { }
    }

    public void Shutdown()
    {
        _timer.Stop();
        Save();
        _store.SaveCache(_client.Cache);
    }

    /// <summary>Für den Bildschirmfoto-Modus.</summary>
    internal void SetDemo(Action<MainViewModel> fill)
    {
        fill(this);
        Regroup();
    }
}

public sealed record Choice(string Label, object Value);

public sealed record HistoryRow(string Title, string Sub, bool Ok)
{
    public string Glyph => Ok ? "\uE73E" : "\uE783";
}
