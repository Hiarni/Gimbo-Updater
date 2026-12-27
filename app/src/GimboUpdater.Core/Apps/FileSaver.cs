using System.Diagnostics;
using System.Runtime.InteropServices;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Apps;

/// <summary>Release-Dateien für den Benutzer speichern (portable ZIP, APK): nur von GitHub über https, mit Prüfsumme, nie ausführen.</summary>
public static class FileSaver
{
    /// <summary>Der Ordner „Downloads“ des Benutzers (auch wenn er verschoben wurde).</summary>
    public static string DownloadsFolder
    {
        get
        {
            var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out var p) == 0)
                try
                {
                    if (Marshal.PtrToStringUni(p) is { Length: > 0 } path) return path;
                }
                finally
                {
                    Marshal.FreeCoTaskMem(p);
                }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    /// <summary>Lädt die Datei nach <paramref name="folder"/>; eine gleichnamige andere Datei bleibt, die neue bekommt „(2)“ usw.</summary>
    /// <returns>Pfad der fertigen Datei.</returns>
    public static async Task<string> SaveAsync(HttpClient http, string owner, string repo, ReleaseAsset asset, string folder,
        IProgress<(long Done, long Total)>? progress = null, CancellationToken ct = default)
    {
        CheckSource(owner, repo, asset.Url);
        // ohne Prüfsumme ließe sich eine unterwegs veränderte Datei nicht erkennen
        if (asset.Sha256 is not { } sha)
            throw new InvalidOperationException(L.T("GitHub nennt für diese Datei keine Prüfsumme, sie wird nicht gespeichert.", "GitHub lists no checksum for this file, so it is not saved."));
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(asset.Name));
        if (File.Exists(target) && await Installer.HashAsync(target, ct).ConfigureAwait(false) == sha) return target;
        var part = Path.Combine(folder, Path.GetFileName(asset.Name) + "." + Guid.NewGuid().ToString("N")[..8] + ".part");
        try
        {
            await FetchAsync(http, asset.Url, part, asset.Size, progress, ct).ConfigureAwait(false);
            if (await Installer.HashAsync(part, ct).ConfigureAwait(false) != sha)
                throw new InvalidOperationException(L.T("Die geladene Datei ist beschädigt (Prüfsumme stimmt nicht).", "The downloaded file is damaged (checksum mismatch)."));
            target = FreeName(target);
            File.Move(part, target);
            return target;
        }
        finally
        {
            try { File.Delete(part); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Nur Dateien aus dem Release-Bereich des genannten Repos auf github.com.</summary>
    public static void CheckSource(string owner, string repo, Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps || !url.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || !url.AbsolutePath.StartsWith($"/{owner}/{repo}/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L.T("Die Download-Adresse gehört nicht zum Repo.", "The download address does not belong to the repository."));
    }

    /// <summary>„Name.zip“, sonst „Name (2).zip“, „Name (3).zip“ …</summary>
    public static string FreeName(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var n = 2; ; n++)
            if (Path.Combine(dir, $"{stem} ({n}){ext}") is var p && !File.Exists(p)) return p;
    }

    /// <summary>Lädt <paramref name="url"/> nach <paramref name="file"/> und meldet den Fortschritt (geladene und gesamte Bytes).</summary>
    /// <param name="stall">So lange darf nichts ankommen (Standard 60 s), dann ist es ein Fehler: nach Ruhezustand oder WLAN-Wechsel
    /// merkt die Verbindung sonst nie, dass die Gegenstelle weg ist, und blockiert alle weiteren Updates.</param>
    /// <exception cref="TimeoutException">Verbindung steht.</exception>
    internal static async Task FetchAsync(HttpClient http, Uri url, string file, long size, IProgress<(long Done, long Total)>? progress, CancellationToken ct, TimeSpan? stall = null)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            await FetchAsync(http, url, file, size, progress, idle, stall ?? TimeSpan.FromSeconds(60)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException(L.T("Die Verbindung zu GitHub steht, der Download wurde beendet.", "The connection to GitHub stalled, the download was stopped."));
        }
    }

    private static async Task FetchAsync(HttpClient http, Uri url, string file, long size, IProgress<(long Done, long Total)>? progress, CancellationTokenSource idle, TimeSpan stall)
    {
        var ct = idle.Token;
        idle.CancelAfter(stall);
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? size;
        await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = File.Create(file);
        var buf = new byte[81920];
        long got = 0;
        int n;
        var last = Stopwatch.StartNew();
        while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            idle.CancelAfter(stall);
            await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
            got += n;
            if (last.ElapsedMilliseconds > 150)
            {
                progress?.Report((got, total));
                last.Restart();
            }
        }
        progress?.Report((got, total));
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
}
