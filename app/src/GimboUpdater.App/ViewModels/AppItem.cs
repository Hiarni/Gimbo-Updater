using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.ViewModels;

public enum ItemState
{
    NotInstalled,
    Unknown,
    Current,
    Update,
    Waiting,
    Downloading,
    Installing,
    Failed,
}

/// <summary>Eine Zeile der App-Liste: was installiert ist, was es auf GitHub gibt und was gerade geschieht.</summary>
public sealed partial class AppItem : ObservableObject
{
    private readonly MainViewModel _owner;

    public AppItem(MainViewModel owner, AppInfo info, HttpClient http)
    {
        _owner = owner;
        Info = info;
        Icon = LoadIcon(info.Repo);
        Portable = new SaveJob(http, info.Owner, info.Repo, () => Release?.Portable, owner.SaveFinished);
    }

    /// <summary>Portable ZIP in „Downloads“ speichern.</summary>
    public SaveJob Portable { get; }

    public AppInfo Info { get; }
    public ImageSource? Icon { get; }
    public string Name => Info.Name;
    public string Repo => Info.Repo;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsInstalled))]
    private Installed? _installed;

    [ObservableProperty]
    private Release? _release;

    [ObservableProperty]
    private ItemState _state = ItemState.Unknown;

    /// <summary>Fehler der letzten Prüfung oder Installation.</summary>
    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _progressText = "";

    [ObservableProperty]
    private bool _newsOpen;

    /// <summary>Lief die App, als „Jetzt“ sie zum Installieren geschlossen hat? Dann danach wieder starten.</summary>
    public bool RestartAfter { get; set; }

    /// <summary>Wartet auf Wunsch des Benutzers (Klick), nicht nur automatisch: dann darf es danach auch mit UAC-Abfrage weitergehen.</summary>
    public bool UserWait { get; set; }

    /// <summary>Die Aufgabe sieht die App laufen, die Oberfläche nicht (andere Sitzung): erst dann wieder fragen.</summary>
    public DateTime? RetryAt { get; set; }

    /// <summary>Die Windows-Nachfrage nach Adminrechten wurde abgelehnt.</summary>
    public bool Declined { get; set; }

    public CancellationTokenSource? Cancel { get; set; }

    public bool IsInstalled => Installed is not null;
    public bool HasUpdate => Installed is not null && Release is not null && Release.Version > Installed.Version;
    public bool IsBusy => State is ItemState.Downloading or ItemState.Installing;
    public bool CanCancel => State == ItemState.Downloading && Cancel is not null;
    public bool ShowProgress => State == ItemState.Downloading;
    public bool HasNews => State is ItemState.Update or ItemState.Waiting && Release is { News.Length: > 0 };
    public string[] News => Release?.News ?? [];
    public string NewsHead => L.T($"Neuerungen in {Release?.VersionText}", $"What's new in {Release?.VersionText}");

    public bool ShowArrow => State is ItemState.Update or ItemState.Waiting or ItemState.Failed && HasUpdate;
    public string OldVersion => ShowArrow ? Installed!.VersionText : "";
    public string NewVersion => ShowArrow ? Release!.VersionText : "";

    /// <summary>Zweite Zeile: nach den Versionen (falls gezeigt) der Rest.</summary>
    public string Detail => State switch
    {
        ItemState.NotInstalled => Info.Description + (Release is { } r ? " · " + r.VersionText : ""),
        ItemState.Downloading => ProgressText,
        ItemState.Installing => ProgressText is { Length: > 0 } p ? p : L.T("wird installiert …", "installing …"),
        ItemState.Failed => (ShowArrow ? " · " : "") + Error,
        ItemState.Waiting => " · " + L.T("läuft gerade, wird nach dem Schließen installiert", "running, installs once it is closed"),
        ItemState.Update => " · " + Installer.SizeText(Release!.Size) + (Release.Signed ? L.T(" · signiert", " · signed") : L.T(" · nicht signiert", " · not signed")),
        _ when Installed is { } i => i.VersionText + " · " + (i.PerMachine ? L.T("für alle Benutzer", "for all users") : L.T("nur für mich", "just for me"))
                                     + (Error is { Length: > 0 } e ? " · " + e : ""),
        _ => Info.Description,
    };

    public string Chip => State switch
    {
        ItemState.Update => L.T("NEU", "NEW"),
        ItemState.Waiting => L.T("WARTET", "WAITING"),
        ItemState.Current => L.T("AKTUELL", "UP TO DATE"),
        ItemState.Failed => L.T("FEHLER", "ERROR"),
        ItemState.Unknown when Installed is not null && Error is { Length: > 0 } => L.T("NICHT GEPRÜFT", "NOT CHECKED"),
        _ => "",
    };

    public string ChipKind => State switch
    {
        ItemState.Update => "New",
        ItemState.Waiting => "Warn",
        ItemState.Current => "Ok",
        ItemState.Failed => "Error",
        ItemState.Unknown when Installed is not null && Error is { Length: > 0 } => "Warn",
        _ => "None",
    };

    public string PrimaryText => State switch
    {
        ItemState.Update => L.T("Aktualisieren", "Update"),
        ItemState.Waiting => L.T("Jetzt", "Now"),
        ItemState.NotInstalled => L.T("Installieren", "Install"),
        ItemState.Failed when HasUpdate => L.T("Erneut versuchen", "Try again"),
        ItemState.Failed when Installed is null => L.T("Erneut versuchen", "Try again"),
        _ when Installed?.Exe is not null => L.T("Öffnen", "Open"),
        _ => "",
    };

    public bool PrimaryAccent => State == ItemState.Update;
    public bool ShowPrimary => !IsBusy && PrimaryText.Length > 0 && !(State == ItemState.NotInstalled && Release is null);
    public bool ShowAccentPrimary => ShowPrimary && PrimaryAccent;
    public bool ShowPlainPrimary => ShowPrimary && !PrimaryAccent;
    public string Arrow => ShowArrow ? "  →  " : "";
    public bool ShowMore => Installed is not null && !IsBusy;
    public bool CanPortable => Release?.Portable is not null && !IsBusy;
    public string PortableTip => Release?.Portable is { } z
        ? L.T($"Portable Version herunterladen: {z.Name} ({Installer.SizeText(z.Size)}) in Downloads speichern", $"Download the portable version: save {z.Name} ({Installer.SizeText(z.Size)}) to Downloads")
        : "";
    public string Tip => Release is { } r && State == ItemState.Update
        ? L.T($"{Name} {r.VersionText} laden, prüfen und still installieren", $"Download, verify and silently install {Name} {r.VersionText}")
        : Info.Description;

    /// <summary>Hinweis am schlichten Knopf: was ein Klick tut.</summary>
    public string PrimaryTip => State switch
    {
        ItemState.Waiting => L.T($"{Name} schließen, aktualisieren und danach wieder starten", $"Close {Name}, update it and start it again"),
        ItemState.NotInstalled => L.T($"{Name} laden und das Setup öffnen", $"Download {Name} and open its setup"),
        ItemState.Failed => L.T("Noch einmal laden und installieren", "Download and install again"),
        _ => L.T($"{Name} starten", $"Start {Name}"),
    };

    partial void OnStateChanged(ItemState value) => Refresh();
    partial void OnInstalledChanged(Installed? value) => Refresh();
    partial void OnReleaseChanged(Release? value) => Refresh();
    partial void OnErrorChanged(string? value) => Refresh();
    partial void OnProgressTextChanged(string value) => OnPropertyChanged(nameof(Detail));

    public void Refresh()
    {
        foreach (var p in new[]
                 {
                     nameof(HasUpdate), nameof(IsBusy), nameof(CanCancel), nameof(ShowProgress), nameof(HasNews), nameof(News), nameof(NewsHead),
                     nameof(ShowArrow), nameof(OldVersion), nameof(NewVersion), nameof(Detail), nameof(Chip), nameof(ChipKind),
                     nameof(PrimaryText), nameof(PrimaryAccent), nameof(ShowPrimary), nameof(ShowMore), nameof(Tip), nameof(PrimaryTip),
                     nameof(ShowAccentPrimary), nameof(ShowPlainPrimary), nameof(Arrow), nameof(CanPortable), nameof(PortableTip),
                 })
            OnPropertyChanged(p);
    }

    /// <summary>Zustand aus Installiert und Release ableiten (nicht während einer Arbeit).</summary>
    /// <param name="done">Die Installation ist vorbei: auch aus „wird geladen/installiert“ heraus neu einordnen.</param>
    public void Settle(bool waiting = false, bool done = false)
    {
        if (IsBusy && !done) return;
        if (!waiting)
        {
            UserWait = false;
            RetryAt = null;
        }
        State = Installed is null ? ItemState.NotInstalled
            : HasUpdate ? (waiting ? ItemState.Waiting : ItemState.Update)
            : Release is not null ? ItemState.Current
            : ItemState.Unknown;
    }

    [RelayCommand]
    private Task Primary() => State switch
    {
        ItemState.Update or ItemState.Failed when HasUpdate => _owner.InstallAsync(this, force: false),
        ItemState.Waiting => _owner.InstallAsync(this, force: true),
        ItemState.NotInstalled or ItemState.Failed when Installed is null => _owner.InstallNewAsync(this),
        _ => Task.Run(Open),
    };

    [RelayCommand]
    private void Open() => Start("");

    /// <summary>Nach einem Update wieder starten, dort wo die App vorher saß.</summary>
    public void Restart() => Start(Info.RestartArgs);

    private void Start(string args)
    {
        if (Installed?.Exe is not { } exe || !File.Exists(exe)) return;
        try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    [RelayCommand]
    private void GitHub() => App.OpenUrl((Release?.PageUrl ?? Info.RepoUrl).ToString());

    [RelayCommand]
    private void ToggleNews() => NewsOpen = !NewsOpen;

    /// <summary>„…“: Menü unter dem Knopf.</summary>
    [RelayCommand]
    private void More(UIElement button)
    {
        var menu = Menus.ForApp(_owner, this);
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    [RelayCommand]
    private void CancelDownload() => Cancel?.Cancel();

    /// <summary>Eingebautes Symbol unter Assets/apps.</summary>
    public static ImageSource? LoadIcon(string name)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri($"pack://application:,,,/Assets/apps/{name}.png");
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (IOException)
        {
            // neue App ohne eingebautes Bild: das Programmsymbol der Gimbo-Familie reicht
            return null;
        }
    }
}
