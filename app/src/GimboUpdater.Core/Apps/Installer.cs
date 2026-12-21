using System.Diagnostics;
using System.Security.Cryptography;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Apps;

/// <summary>Setup laden, Signatur und Prüfsumme prüfen, ausführen. Ohne gültige Gimbo-Signatur wird nichts geladen.</summary>
public static class Installer
{
    /// <summary>Lädt das Setup nach <paramref name="folder"/> und prüft es; gibt den Pfad der fertigen, geprüften Datei zurück.</summary>
    /// <param name="progress">Geladene und gesamte Bytes.</param>
    public static async Task<string> DownloadAsync(HttpClient http, AppInfo app, Release release, string folder,
        IProgress<(long Done, long Total)>? progress = null, CancellationToken ct = default)
    {
        CheckTrust(app, release);
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, release.AssetName);
        // schon geladen und unverändert? (z. B. nach „wartet aufs Schließen“)
        if (File.Exists(target) && await HashAsync(target, ct).ConfigureAwait(false) == release.Sha256) return target;
        var part = target + ".part";
        try
        {
            using (var resp = await http.GetAsync(release.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? release.Size;
                await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var dst = File.Create(part);
                var buf = new byte[81920];
                long got = 0;
                int n;
                var last = Stopwatch.StartNew();
                while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
                {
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
            if (await HashAsync(part, ct).ConfigureAwait(false) != release.Sha256)
                throw new InvalidOperationException(L.T("Das geladene Setup ist beschädigt (Prüfsumme stimmt nicht). Es wurde nichts installiert.",
                                                        "The downloaded setup is damaged (checksum mismatch). Nothing was installed."));
            File.Move(part, target, true);
            return target;
        }
        finally
        {
            TryDelete(part);
        }
    }

    /// <summary>Nur Setups, deren Prüfsumme mit dem Gimbo-Schlüssel signiert ist, von GitHub über https, aus dem Repo der App.</summary>
    public static void CheckTrust(AppInfo app, Release release)
    {
        if (!release.Signed || release.Sha256 is not { Length: 64 })
            throw new InvalidOperationException(L.T($"{app.Name} {release.VersionText} hat keine gültige Gimbo-Signatur und wird darum nicht installiert.",
                                                    $"{app.Name} {release.VersionText} has no valid Gimbo signature and is therefore not installed."));
        var u = release.AssetUrl;
        if (u.Scheme != Uri.UriSchemeHttps || !u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || !u.AbsolutePath.StartsWith($"/{app.Owner}/{app.Repo}/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L.T("Die Download-Adresse gehört nicht zum Repo der App.", "The download address does not belong to the app's repository."));
    }

    /// <summary>Prüft die Datei unmittelbar vor dem Start noch einmal und führt das Setup still aus.</summary>
    /// <returns>Exit-Code des Setups (0 = installiert).</returns>
    public static Task<int> RunSilentAsync(AppInfo app, Release release, string setup, CancellationToken ct = default) =>
        RunSilentAsync(app, release, setup, "", elevate: false, ct);

    /// <param name="elevate">Mit UAC-Abfrage (App unter „Programme“, ohne Admin-Aufgabe).</param>
    public static async Task<int> RunSilentAsync(AppInfo app, Release release, string setup, string extraArgs, bool elevate, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(setup, (app.SilentArgs + " " + extraArgs).Trim()) { WorkingDirectory = Path.GetDirectoryName(setup)! };
        if (elevate)
        {
            psi.UseShellExecute = true;
            psi.Verb = "runas";
        }
        else
        {
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
        }
        using var p = await StartVerifiedAsync(release, setup, psi, ct).ConfigureAwait(false);
        await WaitAsync(p, TimeSpan.FromMinutes(15), ct).ConfigureAwait(false);
        return p.ExitCode;
    }

    /// <summary>Wartet auf das Setup. Zu lange ist ein Fehler, kein Abbruch: nur <paramref name="ct"/> bricht ab.</summary>
    internal static async Task WaitAsync(Process p, TimeSpan limit, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);
        try
        {
            await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException(L.T($"Das Setup antwortet seit {limit.TotalMinutes:0} Minuten nicht.", $"The setup has not responded for {limit.TotalMinutes:0} minutes."));
        }
    }

    /// <summary>Neue App: Setup mit seinen Fenstern (es fragt selbst nach Adminrechten, wenn es sie braucht).</summary>
    public static async Task<int> RunInteractiveAsync(Release release, string setup, CancellationToken ct = default)
    {
        using var p = await StartVerifiedAsync(release, setup, new ProcessStartInfo(setup) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(setup)! }, ct)
            .ConfigureAwait(false);
        await p.WaitForExitAsync(ct).ConfigureAwait(false);
        return p.ExitCode;
    }

    /// <summary>Startet das Setup erst nach der Prüfung und hält die Datei bis zum Start gegen Ändern gesperrt.</summary>
    public static async Task<Process> StartVerifiedAsync(Release release, string setup, ProcessStartInfo psi, CancellationToken ct = default)
    {
        await using (await LockVerifiedAsync(release, setup, ct).ConfigureAwait(false))
            return Process.Start(psi) ?? throw new InvalidOperationException("Setup did not start");
    }

    /// <summary>
    /// Prüft die Prüfsumme am geöffneten Griff und gibt ihn offen zurück. Solange er offen ist, kann niemand die Datei ändern,
    /// umbenennen oder löschen, auch nicht während der UAC-Abfrage (der Download-Ordner des Benutzers ist für jedes seiner Programme beschreibbar).
    /// </summary>
    public static async Task<FileStream> LockVerifiedAsync(Release release, string setup, CancellationToken ct = default)
    {
        var fs = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (release.Sha256 is not { Length: 64 } || Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false)).ToLowerInvariant() != release.Sha256)
                throw new InvalidOperationException(L.T("Das Setup wurde nach dem Laden verändert. Es wurde nichts installiert.",
                                                        "The setup was changed after downloading. Nothing was installed."));
            return fs;
        }
        catch
        {
            await fs.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<string> HashAsync(string file, CancellationToken ct = default)
    {
        await using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false)).ToLowerInvariant();
    }

    /// <summary>Alte Setups im Download-Ordner aufräumen (älter als einen Tag).</summary>
    public static void Cleanup(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder))
                if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)) TryDelete(f);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static string SizeText(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / (double)(1L << 30)).ToString("0.0", L.Culture) + " GB",
        >= 1L << 20 => (bytes / (double)(1L << 20)).ToString("0.0", L.Culture) + " MB",
        >= 1L << 10 => (bytes / 1024.0).ToString("0", L.Culture) + " KB",
        _ => bytes + " B",
    };

    private static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch { }
    }
}
