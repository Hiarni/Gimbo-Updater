using System.Net.Http;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.ViewModels;

/// <summary>Eine Release-Datei in „Downloads“ speichern (portable ZIP, APK) und danach im Ordner zeigen. Nie ausführen.</summary>
public sealed partial class SaveJob(HttpClient http, string owner, string repo, Func<ReleaseAsset?> asset, Action<SaveJob> finished) : ObservableObject
{
    private CancellationTokenSource? _cancel;
    private Task _load = Task.CompletedTask;

    /// <summary>Beim Beenden: abbrechen; die Aufgabe endet, sobald die angefangene Datei gelöscht ist (ohne den UI-Thread zu brauchen).</summary>
    public Task Abort()
    {
        _cancel?.Cancel();
        return _load;
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote))]
    private bool _busy;

    /// <summary>0 … 1.</summary>
    [ObservableProperty]
    private double _progress;

    /// <summary>Fortschritt, gespeichert oder Fehler. Gespeichert steht nur in der Leiste unten im Fenster, der Rest auch unter dem Eintrag.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote))]
    private string? _note;

    [ObservableProperty]
    private string? _path;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote))]
    private bool _failed;

    public bool HasNote => (Busy || Failed) && Note is { Length: > 0 };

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
            var load = FileSaver.SaveAsync(http, owner, repo, a, FileSaver.DownloadsFolder,
                new Progress<(long Done, long Total)>(p =>
                {
                    Progress = p.Total > 0 ? (double)p.Done / p.Total : 0;
                    Note = L.T($"wird geladen … {Installer.SizeText(p.Done)} von {Installer.SizeText(p.Total)}",
                               $"downloading … {Installer.SizeText(p.Done)} of {Installer.SizeText(p.Total)}");
                }), _cancel.Token);
            _load = load;
            var path = await load;
            Path = path;
            Note = L.T($"In Downloads gespeichert: {System.IO.Path.GetFileName(path)}", $"Saved to Downloads: {System.IO.Path.GetFileName(path)}")
                   + (a.Signed ? "" : L.T(" · nicht signiert", " · not signed"));
        }
        catch (OperationCanceledException)
        {
            Note = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException)
        {
            Failed = true;
            Note = ex is HttpRequestException ? L.T("Laden fehlgeschlagen: keine Verbindung zu GitHub", "Download failed: no connection to GitHub") : ex.Message;
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            Busy = false;
            if (Note is not null) finished(this);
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
}
