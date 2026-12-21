using System.Diagnostics;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Admin;

/// <summary>
/// Läuft mit Adminrechten (Windows-Aufgabe). Nimmt aus den Aufträgen nur Repo-Namen, prüft sie gegen den eingebauten Katalog,
/// holt Release und Signatur selbst von GitHub, lädt in den geschützten Programmordner und installiert still.
/// </summary>
public static class AdminRunner
{
    public static async Task<int> RunAsync(string version, CancellationToken ct = default)
    {
        using var mutex = new Mutex(false, @"Global\GimboUpdater.Admin");
        try
        {
            if (!mutex.WaitOne(TimeSpan.FromMinutes(30))) return 2;
        }
        catch (AbandonedMutexException)
        {
        }
        try
        {
            var downloads = Path.Combine(AppContext.BaseDirectory, "downloads");
            using var http = ReleaseClient.CreateHttp(version, MachineProxy.Get());
            var client = new ReleaseClient(http);
            // Aufträge, die während der Arbeit dazukommen, noch mitnehmen
            for (var round = 0; round < 10; round++)
            {
                var requests = AdminBridge.TakeRequests();
                if (requests.Count == 0) break;
                // gleich bestätigen: die Oberfläche erkennt daran, dass die Aufgabe den Auftrag angenommen hat
                foreach (var repo in requests.SelectMany(r => r.Apps).Distinct(StringComparer.OrdinalIgnoreCase))
                    if (Catalog.Find(repo) is { } known) AdminBridge.WriteStatus(known.Repo, new AdminState { Phase = AdminPhase.Queued });
                foreach (var repo in requests.SelectMany(r => r.Apps).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (Catalog.Find(repo) is not { } app) continue;
                    // Selbst-Update zuletzt: das Setup beendet auch diesen Prozess
                    if (app.IsSelf) continue;
                    Acknowledge();
                    await OneAsync(client, http, app, downloads, ct);
                }
                if (requests.SelectMany(r => r.Apps).Any(r => r.Equals(Catalog.SelfRepo, StringComparison.OrdinalIgnoreCase)))
                {
                    await OneAsync(client, http, Catalog.Find(Catalog.SelfRepo)!, downloads, ct);
                    break;
                }
            }
            Installer.Cleanup(downloads);
            return 0;
        }
        finally
        {
            try { mutex.ReleaseMutex(); } catch { }
        }
    }

    /// <summary>Aufträge, die während der Arbeit dazukommen, gleich bestätigen (sonst meldet die Oberfläche nach 3 Minuten einen Fehler).</summary>
    private static void Acknowledge()
    {
        var status = AdminBridge.ReadStatus();
        foreach (var repo in AdminBridge.PeekRequests().Distinct(StringComparer.OrdinalIgnoreCase))
            if (Catalog.Find(repo) is { } app && !(status.TryGetValue(app.Repo, out var s) && s.Phase == AdminPhase.Queued))
                AdminBridge.WriteStatus(app.Repo, new AdminState { Phase = AdminPhase.Queued });
    }

    private static async Task OneAsync(ReleaseClient client, HttpClient http, AppInfo app, string downloads, CancellationToken ct)
    {
        var state = new AdminState { Phase = AdminPhase.Queued };
        void Set(AdminPhase phase, string? message = null)
        {
            state.Phase = phase;
            state.Message = message;
            AdminBridge.WriteStatus(app.Repo, state);
        }
        try
        {
            // nur Kopien unter „Programme“; Benutzer-Installationen macht die Oberfläche selbst
            if (Detector.Find(app) is not { PerMachine: true } inst)
            {
                Set(AdminPhase.Failed, L.T("Nicht für alle Benutzer installiert.", "Not installed for all users."));
                return;
            }
            var release = await client.LatestAsync(app, ct);
            if (release is null || release.Version <= inst.Version)
            {
                state.Version = inst.VersionText;
                Set(AdminPhase.Current);
                return;
            }
            state.Version = release.VersionText;
            Installer.CheckTrust(app, release);
            // läuft sie, wartet das Update: schließen kann sie nur die Oberfläche in der Sitzung des Benutzers, nie die Aufgabe
            // (sonst könnte jeder angemeldete Benutzer die Apps eines anderen beenden lassen)
            if (!app.IsSelf && Running.Is(app, inst))
            {
                Set(AdminPhase.Waiting);
                return;
            }
            Set(AdminPhase.Downloading);
            var last = DateTime.MinValue;
            var setup = await Installer.DownloadAsync(http, app, release, downloads, new Progress<(long Done, long Total)>(p =>
            {
                state.Done = p.Done;
                state.Total = p.Total;
                if ((DateTime.UtcNow - last).TotalMilliseconds < 400) return;
                last = DateTime.UtcNow;
                try { AdminBridge.WriteStatus(app.Repo, state); } catch (IOException) { }
            }), ct);
            if (app.IsSelf)
            {
                // nicht warten: das Setup ersetzt diese EXE. Neu starten kann es die Oberfläche als SYSTEM nicht (=2):
                // „Installing“ erst, wenn es wirklich läuft, dann beendet sich die Oberfläche und ihr Wächter startet die neue Fassung
                await Installer.VerifyAsync(release, setup, ct);
                using (Process.Start(new ProcessStartInfo(setup, app.SilentArgs + " /SELFUPDATE=2") { UseShellExecute = false, CreateNoWindow = true })
                       ?? throw new InvalidOperationException("Setup did not start"))
                    Set(AdminPhase.Installing);
                return;
            }
            Set(AdminPhase.Installing);
            var code = await Installer.RunSilentAsync(app, release, setup, ct);
            var now = Detector.Find(app);
            if (code == 0 && now is not null && now.Version >= release.Version) Set(AdminPhase.Done);
            else Set(AdminPhase.Failed, L.T($"Setup meldet Fehler {code}.", $"Setup reported error {code}."));
        }
        catch (ReleaseException ex)
        {
            Set(AdminPhase.Failed, ex.Kind == ReleaseError.RateLimit ? L.T("GitHub-Limit erreicht, später noch einmal.", "GitHub limit reached, try again later.") : ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Set(AdminPhase.Failed, ex.Message);
        }
    }
}
