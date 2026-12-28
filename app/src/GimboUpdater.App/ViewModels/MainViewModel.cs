using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Shell;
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
        var extras = Extras.All.Select(e => new ExtraItem(this, _http, e)).ToList();
        ExtrasAndroid = extras.Where(e => e.Info.Group == ExtraGroup.Android).ToList();
        ExtrasTv = extras.Where(e => e.Info.Group == ExtraGroup.Tv).ToList();
        ExtrasMore = extras.Where(e => e.Info.Group == ExtraGroup.Extension).ToList();
        ExtraItems = extras;
        foreach (var i in Items) i.PropertyChanged += OnItemChanged;
        Self = Items.First(i => i.Info.IsSelf);
        _noticeTimer.Tick += (_, _) => CloseNotice();
        if (!demo)
        {
            _timer.Tick += async (_, _) =>
            {
                // „heute 14:00“ stimmt nach Mitternacht nicht mehr
                if (_day != DateTime.Today)
                {
                    _day = DateTime.Today;
                    Regroup();
                }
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
    private DateTime _day = DateTime.Today;

    /// <summary>GitHub-Limit: erst ab dieser Zeit wieder von selbst prüfen.</summary>
    private DateTimeOffset? _limitUntil;

    public AppSettings Settings { get; }
    public List<AppItem> Items { get; }
    public AppItem Self { get; }

    public ObservableCollection<AppItem> Updates { get; } = [];

    /// <summary>Alles Installierte, Updates zuerst (Seite „Apps“).</summary>
    public ObservableCollection<AppItem> Installed { get; } = [];

    public ObservableCollection<AppItem> Available { get; } = [];

    /// <summary>Rechte Spalte: alles andere zum Herunterladen, nach Gerät.</summary>
    public IReadOnlyList<ExtraItem> ExtraItems { get; }
    public IReadOnlyList<ExtraItem> ExtrasAndroid { get; }
    public IReadOnlyList<ExtraItem> ExtrasTv { get; }
    public IReadOnlyList<ExtraItem> ExtrasMore { get; }

    /// <summary>Für die Karte am Infobereich: die letzten Installationen.</summary>
    public ObservableCollection<HistoryRow> Recent { get; } = [];

    /// <summary>Zum Melden über dem Infobereich: Art (New, Ok, Error), Titel, Text.</summary>
    public event Action<string, string, string>? Announce;

    private IEnumerable<SaveJob> SaveJobs => Items.Select(i => i.Portable).Concat(ExtraItems.Select(e => e.Save));

    [ObservableProperty]
    private bool _isChecking;

    [ObservableProperty]
    private string? _checkError;

    private int _checkDone, _checkTotal;

    public string VersionText => App.VersionText;

    // ---------- Zusammenfassung für Kopf, Karte und Symbol

    public int UpdateCount => Updates.Count(i => i.State is ItemState.Update or ItemState.Waiting or ItemState.Failed);
    public int InstalledCount => Items.Count(i => i.IsInstalled);
    public int CurrentCount => Items.Count(i => i.IsInstalled && i.State == ItemState.Current);
    private int UncheckedCount => Items.Count(i => i.IsInstalled && i.State == ItemState.Unknown);
    public int MissingCount => Items.Count(i => !i.IsInstalled && !i.Info.IsSelf);
    public bool HasUpdates => UpdateCount > 0;
    public bool CanUpdateAll => HasUpdates && Busy is null;
    public AppItem? Busy => Items.FirstOrDefault(i => i.IsBusy);

    public double CurrentFraction => InstalledCount == 0 ? 0 : (double)CurrentCount / InstalledCount;
    public double MissingFraction => Items.Count < 2 ? 0 : (double)MissingCount / (Items.Count - 1);
    public string RingText => $"{CurrentCount} / {InstalledCount}";

    public string RingSub
    {
        get
        {
            if (UpdateCount > 0) return UpdateCount == 1 ? L.T("1 Update bereit", "1 update ready") : L.T($"{UpdateCount} Updates bereit", $"{UpdateCount} updates ready");
            var skipped = Items.Count(i => i.IsInstalled && Skipped(i));
            if (skipped > 0) return L.T($"{skipped} übersprungen", $"{skipped} skipped");
            var open = InstalledCount - CurrentCount;
            return open > 0 && Busy is null ? L.T($"{open} nicht geprüft", $"{open} not checked") : L.T("alles auf Stand", "all up to date");
        }
    }

    public string UpdatesSize
    {
        get
        {
            var sum = Updates.Where(i => i.HasUpdate).Sum(i => i.Release!.Size);
            return sum > 0 ? L.T($"zusammen {Installer.SizeText(sum)}", $"{Installer.SizeText(sum)} in total") : "";
        }
    }

    public string CurrentText => UpdateCount > 0 ? L.T($"{CurrentCount} aktuell, {UpdateCount} mit Update", $"{CurrentCount} up to date, {UpdateCount} with an update")
        : L.T($"{CurrentCount} aktuell", $"{CurrentCount} up to date");

    /// <summary>Uhrzeit der letzten Suche für die Titelleiste, an anderen Tagen das Datum.</summary>
    public string CheckedText => Settings.LastCheck is { } t ? t.Date == DateTime.Today ? $"{t:HH:mm}" : t.ToString("d", L.Culture) : "–";

    public string Headline => Busy is { } b
        ? (b.State == ItemState.Installing ? L.T($"{b.Name} wird installiert", $"Installing {b.Name}") : L.T($"{b.Name} wird geladen", $"Downloading {b.Name}"))
        : IsChecking ? L.T("Sucht nach Updates …", "Checking for updates …")
        : UpdateCount switch
        {
            0 when InstalledCount > 0 && UncheckedCount == InstalledCount => L.T("Noch nicht geprüft", "Not checked yet"),
            0 when UncheckedCount is > 0 and var open => open == 1 ? L.T("1 App nicht geprüft", "1 app not checked") : L.T($"{open} Apps nicht geprüft", $"{open} apps not checked"),
            0 => L.T("Alles aktuell", "Everything up to date"),
            1 => L.T("1 Update verfügbar", "1 update available"),
            var n => L.T($"{n} Updates verfügbar", $"{n} updates available"),
        };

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

    // Arbeit in der Titelleiste und am Symbol in der Taskleiste
    public bool IsWorking => Busy is not null || IsChecking;
    public string WorkTitle => Busy?.Name ?? L.T("Suche nach Updates", "Checking for updates");
    public string WorkStatus => Busy is { } b ? b.Detail : _checkTotal > 0 ? L.T($"{_checkDone} von {_checkTotal}", $"{_checkDone} of {_checkTotal}") : "";
    public double WorkFraction => Busy is { } b ? (b.State == ItemState.Installing ? 1 : b.Progress) : _checkTotal > 0 ? (double)_checkDone / _checkTotal : 0;
    public bool CanCancelWork => Busy?.CanCancel == true;

    public TaskbarItemProgressState TaskbarState => Busy switch
    {
        null => TaskbarItemProgressState.None,
        { State: ItemState.Downloading, Progress: > 0 } => TaskbarItemProgressState.Normal,
        _ => TaskbarItemProgressState.Indeterminate,
    };

    [RelayCommand]
    private void CancelWork() => Busy?.CancelDownloadCommand.Execute(null);

    /// <summary>Zustand für Punkte und Symbol: Blau bei Updates, Türkis bei Arbeit, Gelb bei Fehler der Suche, Grün sonst.</summary>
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
                     nameof(UpdateCount), nameof(InstalledCount), nameof(CurrentCount), nameof(MissingCount), nameof(HasUpdates), nameof(CanUpdateAll), nameof(Busy),
                     nameof(CurrentFraction), nameof(MissingFraction), nameof(RingText), nameof(RingSub), nameof(UpdatesSize), nameof(CurrentText), nameof(CheckedText),
                     nameof(Headline), nameof(PageSub), nameof(IsWorking), nameof(WorkTitle), nameof(WorkStatus), nameof(WorkFraction), nameof(CanCancelWork),
                     nameof(TaskbarState), nameof(DotKind), nameof(FilterAll), nameof(FilterInstalled), nameof(FilterUpdates), nameof(FilterWindows), nameof(FilterOther),
                     nameof(ShowInstalledCard), nameof(ShowUpdatesCard), nameof(ShowNoUpdates), nameof(ShowWindowsCard), nameof(SelfStatus),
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
        Sync(Installed, Updates.Concat(Items.Where(i => i.IsInstalled && !Updates.Contains(i))).ToList());
        Sync(Available, Items.Where(i => !i.IsInstalled && !i.Info.IsSelf && Settings.ShowAvailable));
        Recent.Clear();
        foreach (var h in Settings.History.Where(h => Catalog.Find(h.Repo) is not null).Take(3)) Recent.Add(new HistoryRow(Catalog.Find(h.Repo)!.Name, h.Version, When(h.At), h.Ok));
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
        DropWaiting();
        foreach (var i in Items.Where(i => i.State == ItemState.Waiting).ToList())
        {
            if (i.State == ItemState.Waiting && !Running.Is(i.Info, i.Installed) && (i.RetryAt is null || DateTime.Now >= i.RetryAt)) await InstallAsync(i, force: false, automatic: true);
        }
        if (Settings.Mode == UpdateMode.Off || IsChecking || _limitUntil > DateTimeOffset.Now) return;
        if (Settings.LastCheck is null || DateTime.Now - Settings.LastCheck.Value >= TimeSpan.FromHours(Settings.CheckHours))
            await CheckAsync();
    }

    /// <summary>
    /// Automatisch vorgemerkte Updates zurück zum Klicken, wenn sie nicht mehr von selbst laufen sollen: Regel geändert („Aus“, „Nur Hinweis“,
    /// „Ignorieren“) oder ohne Admin-Aufgabe nur noch mit UAC-Abfrage möglich.
    /// </summary>
    private void DropWaiting()
    {
        foreach (var i in Items.Where(i => i.State == ItemState.Waiting && !i.UserWait && (!Quiet(i) || Settings.Effective(i.Repo) != UpdateMode.Auto)).ToList()) i.Settle();
    }

    [RelayCommand]
    private Task Check() => CheckAsync();

    public async Task CheckAsync()
    {
        if (IsChecking || _demo) return;
        _checkDone = _checkTotal = 0; // vor IsChecking: das meldet schon den Fortschritt
        IsChecking = true;
        CheckError = null;
        try
        {
            // Registry lesen geht schnell: neu Installiertes oder Entferntes gleich mitnehmen
            foreach (var i in Items.Where(i => !i.IsBusy))
            {
                i.Installed = Detector.Find(i.Info);
                i.Settle(i.State == ItemState.Waiting); // auch wenn GitHub danach nicht antwortet
            }
            var targets = Items.Where(i => i.IsInstalled || Settings.ShowAvailable).ToList();
            string? limit = null;
            int offline = 0;
            _checkTotal = targets.Count + (Settings.ShowAvailable ? ExtraItems.Count : 0);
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
                    CheckStep();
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
                    CheckStep();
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
        // offline sucht der Zeitgeber jede Minute: nicht jedes Mal einen Download beginnen, der wieder scheitert und im Verlauf landet
        // (im GitHub-Limit geht das Laden, und gesucht wird erst danach wieder)
        if (CheckError is not null && !(_limitUntil > DateTimeOffset.Now)) return;
        if (Settings.Mode == UpdateMode.Auto || Items.Any(i => Settings.Effective(i.Repo) == UpdateMode.Auto)) await AutoInstallAsync();
    }

    private void CheckStep()
    {
        _checkDone++;
        OnPropertyChanged(nameof(WorkStatus));
        OnPropertyChanged(nameof(WorkFraction));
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
        Announce?.Invoke("New", title, text);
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
        if (Settings.Effective(Self.Repo) == UpdateMode.Auto && Self.HasUpdate && !Skipped(Self) && Self.Release!.Signed && !Self.IsBusy && Busy is null && !SaveJobs.Any(j => j.Busy) && Quiet(Self)
            && !SelfFailedLately(Self.Release.VersionText))
            await InstallAsync(Self, force: true, automatic: true);
    }

    /// <summary>Eigenes Update eben erst gescheitert: von selbst frühestens nach einem Tag wieder, sonst beendet sich das Programm dafür immer aufs Neue.</summary>
    internal bool SelfFailedLately(string version) =>
        Settings.History.Any(h => h.Repo == Self.Repo && h.Version == version && !h.Ok && DateTime.Now - h.At < TimeSpan.FromDays(1));

    /// <summary>Beim Start: das eigene Update über die Admin-Aufgabe hat sich nicht durchgesetzt. Einmal festhalten und melden.</summary>
    public void SelfUpdateFailed(AdminState state)
    {
        if (state.Version is not { } version || Settings.History.Any(h => h.Repo == Self.Repo && h.Version == version && !h.Ok && h.At > state.At.ToLocalTime())) return;
        Settings.AddHistory(Self.Repo, version, false);
        Save();
        Regroup();
        if (Settings.Notify) Announce?.Invoke("Error", L.T("Gimbo Updater nicht aktualisiert", "Gimbo Updater not updated"), L.T($"Das Setup für {version} wurde nicht fertig.", $"The setup for {version} did not finish."));
    }

    // ---------- Installieren

    [RelayCommand]
    private async Task UpdateAll()
    {
        foreach (var i in Updates.Where(i => i.State is ItemState.Update or ItemState.Waiting or ItemState.Failed && i.HasUpdate && !i.Info.IsSelf).ToList())
            if (!Skipped(i)) await InstallAsync(i, force: true); // auch erst übersprungen, während die davor laufen
        if (Self.HasUpdate && !Skipped(Self)) await InstallAsync(Self, force: true);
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
        var skipped = Skipped(item); // eine übersprungene Version darf man trotzdem anklicken
        await _installLock.WaitAsync();
        try
        {
            // inzwischen schon erledigt (zweiter Klick, Zeitgeber)?
            if (item.IsBusy || automatic && item.RetryAt > DateTime.Now) return;
            // in der Schlange übersprungen, ignoriert oder nicht mehr automatisch?
            if (Skipped(item) && (automatic || !skipped)) return;
            if (automatic && !item.UserWait && Settings.Effective(item.Repo) != UpdateMode.Auto) return;
            // oder inzwischen deinstalliert: dann nicht wieder installieren
            item.Installed = Detector.Find(item.Info);
            if (item.Installed is not { } fresh || fresh.Version >= release.Version)
            {
                item.Settle();
                return;
            }
            inst = fresh;
            // während des Wartens auf eine andere Installation geöffnet oder geschlossen?
            running = Running.Is(item.Info, inst);
            if (running && !force && !item.Info.IsSelf)
            {
                item.State = ItemState.Waiting;
                item.RetryAt = null;
                return;
            }
            item.Error = null;
            item.Declined = false;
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
            // erreicht es nicht), der Wächter startet danach die neue Fassung; per UAC schließt und startet das Setup es selbst. Kommt
            // es dort bis hierher, läuft eine portable Kopie woanders: die bleibt offen und zeigt den neuen Stand.
            if (viaTask && item.Info.IsSelf && item.State == ItemState.Installing && item.Error is null)
            {
                RestartWhenInstalled(item.Info, release.VersionText);
                App.Quit();
                return;
            }
            item.Installed = Detector.Find(item.Info);
            var ok = item.Installed is { } now && now.Version >= release.Version;
            if (ok) item.Settle(done: true);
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
            if ((automatic || !WindowShown) && Settings.Notify && ok)
                Announce?.Invoke("Ok", L.T($"{item.Name} aktualisiert", $"{item.Name} updated"), L.T($"Version {release.VersionText} ist installiert.", $"Version {release.VersionText} is installed."));
        }
        catch (OperationCanceledException)
        {
            item.Settle(done: true);
        }
        catch (Exception ex)
        {
            item.State = ItemState.Failed;
            item.Declined = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 };
            item.Error = item.Declined ? L.T("Adminrechte abgelehnt", "Administrator rights declined") : ex.Message;
            if (!item.Declined)
            {
                Settings.AddHistory(item.Repo, release.VersionText, false);
                Save();
            }
        }
        finally
        {
            item.Cancel = null;
            item.UserWait = item.State == ItemState.Waiting && userWait;
            // für das Update geschlossen: wieder starten, auch wenn es nicht geklappt hat
            if (item.RestartAfter && !Running.Is(item.Info, item.Installed)) item.OpenCommand.Execute(null);
            item.RestartAfter = false;
            item.Refresh();
            _installLock.Release();
            Regroup();
            if (item.State == ItemState.Failed) ReportFailure(item, release.VersionText, automatic);
        }
    }

    /// <summary>Ohne Admin-Aufgabe: selbst laden und prüfen, still installieren (bei „Programme“ mit UAC-Abfrage).</summary>
    private async Task DirectAsync(AppItem item, Release release, bool elevate)
    {
        item.Cancel = new CancellationTokenSource();
        item.ProgressText = "";
        item.Progress = 0;
        item.State = ItemState.Downloading;
        string setup;
        try
        {
            setup = await Installer.DownloadAsync(_http, item.Info, release, UserDownloads,
                new Progress<(long Done, long Total)>(p => SetProgress(item, p.Done, p.Total)), item.Cancel.Token);
        }
        catch
        {
            item.RestartAfter = false; // das Setup lief nie: ist die App jetzt zu, hat sie der Benutzer selbst geschlossen
            throw;
        }
        item.Cancel = null;
        // während des Ladens deinstalliert? Dann nicht wieder installieren
        if (Detector.Find(item.Info) is null)
        {
            item.Installed = null;
            throw new OperationCanceledException();
        }
        item.RestartAfter &= Running.Is(item.Info, item.Installed); // inzwischen selbst geschlossen: danach nicht wieder starten
        // während des Ladens geöffnet? Das Setup würde sie samt offener Arbeit schließen: warten, das geladene Setup wird wiederverwendet
        if (!item.Info.IsSelf && !item.RestartAfter && Running.Is(item.Info, item.Installed))
        {
            item.State = ItemState.Waiting;
            item.RetryAt = null;
            return;
        }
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
        item.Progress = 0;
        item.State = ItemState.Downloading;
        item.ProgressText = L.T("wartet auf die Admin-Aufgabe …", "waiting for the admin task …");
        var request = AdminBridge.Request(new AdminRequest { Apps = [item.Repo], German = L.German });
        if (!await Task.Run(AdminBridge.Run))
        {
            AdminReady = false;
            AdminBridge.Withdraw(request);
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
                AdminBridge.Withdraw(request);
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
        AdminBridge.Withdraw(request);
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
            item.Declined = false;
            item.Cancel = new CancellationTokenSource();
            item.ProgressText = "";
            item.Progress = 0;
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
            item.Declined = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 };
            item.Error = item.Declined ? L.T("abgebrochen", "cancelled") : ex.Message;
        }
        finally
        {
            item.Cancel = null;
            item.Refresh();
            _installLock.Release();
            Regroup();
            if (item.State == ItemState.Failed) ReportFailure(item, release.VersionText, automatic: false);
        }
    }

    /// <summary>Fehler beim Installieren: im sichtbaren Fenster als Leiste, sonst als Meldung; automatisch je Version nur einmal.</summary>
    private void ReportFailure(AppItem item, string version, bool automatic)
    {
        if (item.Declined) return; // selbst abgelehnt: steht in der Zeile, mehr braucht es nicht
        var title = L.T($"{item.Name} nicht aktualisiert", $"{item.Name} not updated");
        if (!item.IsInstalled) title = L.T($"{item.Name} nicht installiert", $"{item.Name} not installed");
        if (WindowShown) ShowNotice($"{title}: {item.Error}", error: true);
        else if (Settings.Notify && (!automatic || Settings.Notified.Add($"!{item.Repo}@{version}")))
        {
            Save();
            Announce?.Invoke("Error", title, item.Error ?? "");
        }
    }

    private static bool WindowShown => Application.Current.MainWindow is { IsVisible: true, WindowState: not WindowState.Minimized };

    public static string UserDownloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gimbo Updater", "downloads");

    // ---------- Einstellungen je App (Menü „…“)

    public void SetPolicy(AppItem item, AppPolicy policy)
    {
        Settings.For(item.Repo).Policy = policy;
        Save();
        if (policy == AppPolicy.Ignore) Drop(item);
        DropWaiting();
        Regroup();
        if (Settings.Effective(item.Repo) == UpdateMode.Auto) _ = AutoInstallAsync();
    }

    public void Skip(AppItem item)
    {
        if (item.Release is null) return;
        Settings.For(item.Repo).SkipVersion = item.Release.VersionText;
        Save();
        Drop(item);
        Regroup();
    }

    /// <summary>Wartet oder fehlgeschlagen: zurück auf „Update“, nur so greifen Überspringen und Ignorieren (<see cref="Skipped"/>).</summary>
    private static void Drop(AppItem item)
    {
        if (item.State is ItemState.Waiting or ItemState.Failed) item.Settle();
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
            DropWaiting();
            Regroup();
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
            OnPropertyChanged(nameof(ShowOtherCard));
            if (!value && Filter is "Windows" or "Other") Filter = "All";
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

    public ThemeChoice Theme
    {
        get => Settings.Theme;
        set
        {
            if (Settings.Theme == value) return;
            Settings.Theme = value;
            Save();
            Controls.Design.Apply(Controls.Design.For(value));
            OnPropertyChanged();
        }
    }

    /// <summary>Seitenleiste mit Beschriftung; aus = schmal, nur Symbole.</summary>
    public bool NavLabels
    {
        get => Settings.NavLabels;
        set
        {
            if (Settings.NavLabels == value) return;
            Settings.NavLabels = value;
            Save();
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void ToggleNav() => NavLabels = !NavLabels;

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
        // hängt an Self.Installed, das erst nach dem Aufbau des Fensters feststeht: sonst bleibt „Einrichten“ verborgen
        OnPropertyChanged(nameof(AdminPossible));
        OnPropertyChanged(nameof(AdminText));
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

    public IReadOnlyList<Changelog.Entry> EarlierChanges => Changes.Skip(1).ToList();
    public string LatestChangeTitle => L.T($"Neuerungen in {LatestChange?.Version}", $"What's new in {LatestChange?.Version}");
    public string SelfTitle => L.T($"Installiert: Version {VersionText}", $"Installed: version {VersionText}");

    public string SelfStatus => Self.State switch
    {
        ItemState.Update or ItemState.Waiting => L.T($"Version {Self.Release!.VersionText} ist da · {Installer.SizeText(Self.Release.Size)}", $"Version {Self.Release!.VersionText} is available · {Installer.SizeText(Self.Release.Size)}"),
        ItemState.Downloading or ItemState.Installing or ItemState.Failed => Self.State == ItemState.Failed ? Self.Error ?? "" : Self.Detail,
        ItemState.Current => L.T("Aktuell", "Up to date") + (Settings.LastCheck is { } t ? L.T($" · geprüft {When(t)}", $" · checked {When(t)}") : ""),
        _ when Program.Portable || Self.Installed is null => L.T("Portable Fassung: neue Versionen gibt es auf GitHub", "Portable version: get new versions from GitHub"),
        _ => PageSub,
    };

    // ---------- Seite „Apps“: Filter

    /// <summary>All, Installed, Updates, Windows (nicht installiert) oder Other (andere Geräte).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowInstalledCard), nameof(ShowUpdatesCard), nameof(ShowNoUpdates), nameof(ShowWindowsCard), nameof(ShowOtherCard))]
    private string _filter = "All";

    public string FilterAll => L.T("Alle", "All") + $" · {InstalledCount + (ShowAvailable ? Available.Count + ExtraItems.Count : 0)}";
    public string FilterInstalled => L.T("Installiert", "Installed") + $" · {InstalledCount}";
    public string FilterUpdates => $"Updates · {Updates.Count}";
    public string FilterWindows => L.T("Weitere für Windows", "More for Windows") + $" · {Available.Count}";
    public string FilterOther => L.T("Andere Geräte", "Other devices") + $" · {ExtraItems.Count}";

    public bool ShowInstalledCard => Filter is "All" or "Installed" && Installed.Count > 0;
    public bool ShowUpdatesCard => Filter == "Updates" && Updates.Count > 0;
    public bool ShowNoUpdates => Filter == "Updates" && Updates.Count == 0;
    public bool ShowWindowsCard => Filter is "All" or "Windows" && Available.Count > 0;
    public bool ShowOtherCard => Filter is "All" or "Other" && ShowAvailable;

    // ---------- Leiste unten im Fenster

    private readonly DispatcherTimer _noticeTimer = new();
    private SaveJob? _noticeJob;

    [ObservableProperty]
    private string _notice = "";

    [ObservableProperty]
    private string _noticeKind = "Ok";

    [ObservableProperty]
    private bool _noticeHasFolder;

    /// <summary>Hinweise gehen nach 10 s, Fehler nach 20 s; ein neuer startet die Zeit neu.</summary>
    public void ShowNotice(string text, bool error = false, SaveJob? job = null)
    {
        _noticeJob = job;
        NoticeHasFolder = job?.Path is not null;
        NoticeKind = error ? "Error" : "Ok";
        Notice = text;
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(error ? 20 : 10);
        _noticeTimer.Start();
    }

    /// <summary>Download gespeichert oder fehlgeschlagen: im Fenster als Leiste, sonst als Meldung.</summary>
    public void SaveFinished(SaveJob job)
    {
        ShowNotice(job.Note ?? "", job.Failed, job);
        if (!WindowShown && Settings.Notify)
            Announce?.Invoke(job.Failed ? "Error" : "Ok", job.Failed ? L.T("Download fehlgeschlagen", "Download failed") : L.T("Download fertig", "Download finished"), job.Note ?? "");
    }

    [RelayCommand]
    private void CloseNotice()
    {
        _noticeTimer.Stop();
        Notice = "";
    }

    [RelayCommand]
    private void NoticeFolder() => _noticeJob?.ShowInFolderCommand.Execute(null);

    public void Save()
    {
        if (_demo) return;
        try { _store.Save(Settings); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Shutdown()
    {
        _timer.Stop();
        // laufende Downloads abbrechen und kurz warten, sonst bleibt ihre .part-Datei im Ordner „Downloads“ liegen
        try { Task.WaitAll(SaveJobs.Select(j => j.Abort()).ToArray(), 3000); } catch (AggregateException) { }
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

public sealed record HistoryRow(string Name, string Version, string When, bool Ok)
{
    public string Kind => Ok ? "Ok" : "Error";
    public string Tip => Ok ? L.T($"{Name} {Version} aktualisiert, {When}", $"{Name} {Version} updated, {When}") : L.T($"{Name} {Version} fehlgeschlagen, {When}", $"{Name} {Version} failed, {When}");
}
