using System.Net.Http;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.ViewModels;

/// <summary>Eine Release-Datei in „Downloads“ speichern (portable ZIP, APK) und danach im Ordner zeigen. Nie ausführen.</summary>
public sealed partial class SaveJob(HttpClient http, string owner, string repo, Func<ReleaseAsset?> asset) : ObservableObject
{
    private CancellationTokenSource? _cancel;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote), nameof(ShowFolder))]
    private bool _busy;

    [ObservableProperty]
    private double _progress;

    /// <summary>Zeile unter dem Eintrag: Fortschritt, gespeichert oder Fehler.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote))]
    private string? _note;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFolder))]
    private string? _path;

    [ObservableProperty]
    private bool _failed;

    public bool HasNote => Note is { Length: > 0 };
    public bool ShowFolder => !Busy && Path is not null;

    [RelayCommand]
    private async Task Start()
    {
        if (Busy || asset() is not { } a) return;
        Busy = true;
        Failed = false;
        Path = null;
        Progress = 0;
        Note = L.T("wird geladen …", "downloading …");
        _cancel = new CancellationTokenSource();
        try
        {
            var path = await FileSaver.SaveAsync(http, owner, repo, a, FileSaver.DownloadsFolder,
                new Progress<(long Done, long Total)>(p =>
                {
                    Progress = p.Total > 0 ? 100.0 * p.Done / p.Total : 0;
                    Note = L.T($"wird geladen … {Installer.SizeText(p.Done)} von {Installer.SizeText(p.Total)}",
                               $"downloading … {Installer.SizeText(p.Done)} of {Installer.SizeText(p.Total)}");
                }), _cancel.Token);
            Path = path;
            Note = L.T($"In Downloads gespeichert: {System.IO.Path.GetFileName(path)}", $"Saved to Downloads: {System.IO.Path.GetFileName(path)}")
                   + (a.Signed ? "" : L.T(" · nicht signiert", " · not signed"));
        }
        catch (OperationCanceledException)
        {
            Note = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Failed = true;
            Note = ex is HttpRequestException ? L.T("Laden fehlgeschlagen: keine Verbindung zu GitHub", "Download failed: no connection to GitHub") : ex.Message;
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            Busy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => _cancel?.Cancel();

    [RelayCommand]
    private void ShowInFolder()
    {
        if (Path is not { } p || !File.Exists(p)) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{p}\"") { UseShellExecute = false })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    /// <summary>Für die Bildschirmfotos: gespeichert zeigen, ohne etwas zu laden.</summary>
    public void ShowSaved(string name, bool signed)
    {
        Path = name;
        Note = L.T($"In Downloads gespeichert: {name}", $"Saved to Downloads: {name}") + (signed ? "" : L.T(" · nicht signiert", " · not signed"));
    }
}
