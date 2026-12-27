using System.Diagnostics;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Admin;

public enum AdminPhase
{
    Queued,
    Downloading,
    Installing,
    Waiting,
    Done,
    Current,
    Failed,
}

/// <summary>Stand eines Auftrags an die Admin-Aufgabe, je App.</summary>
public sealed class AdminState
{
    public AdminPhase Phase { get; set; }
    public long Done { get; set; }
    public long Total { get; set; }
    public string? Version { get; set; }
    public string? Message { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}

/// <summary>Auftrag der Oberfläche: nur Repo-Namen, die Aufgabe prüft alles selbst (Katalog, GitHub, Signatur).</summary>
public sealed class AdminRequest
{
    public List<string> Apps { get; set; } = [];

    /// <summary>Sprache der Oberfläche für Fehlertexte; die Aufgabe kennt sonst nur die von Windows.</summary>
    public bool? German { get; set; }
}

/// <summary>
/// Weg zu den Admin-Apps ohne UAC-Abfrage: eine Windows-Aufgabe, die als SYSTEM läuft und die angemeldete Benutzer nur starten dürfen. Aufträge liegen unter %ProgramData%\Gimbo Updater\requests, den Stand schreibt die Aufgabe nach status.json
/// im Programmordner: in ProgramData dürfen Benutzer Dateien anlegen, auch Verknüpfungen, auf die die Aufgabe sonst schreiben würde.
/// </summary>
public static class AdminBridge
{
    public const string TaskName = @"\Gimbo Updater\Admin-Updates";
    public const string RunArg = "--admin-run";
    public const string RegisterArg = "--register-task";
    public const string UnregisterArg = "--unregister-task";

    /// <summary>Start ohne Oberfläche: Admin-Aufgabe, Einrichten oder Entfernen.</summary>
    public static bool IsTaskArg(string arg) => arg is RunArg or RegisterArg or UnregisterArg;

    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Gimbo Updater");
    public static string RequestDir => Path.Combine(DataDir, "requests");
    public static string StatusFile => Path.Combine(AppContext.BaseDirectory, "status.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>Nur eine EXE unter „Programme“ darf mit Adminrechten laufen; dort kann ein Benutzer sie nicht austauschen.</summary>
    public static bool ExeIsProtected(string exe)
    {
        var full = Path.GetFullPath(exe);
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            if (root.Length > 0 && full.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool IsRegistered() => Schtasks($"/query /tn \"{TaskName}\"") == 0;

    /// <summary>Startet die Aufgabe (ohne UAC). false, wenn es sie nicht gibt oder Windows den Start ablehnt.</summary>
    public static bool Run() => Schtasks($"/run /tn \"{TaskName}\"") == 0;

    /// <returns>Die Auftragsdatei, für <see cref="Withdraw"/>.</returns>
    public static string Request(AdminRequest request)
    {
        Directory.CreateDirectory(RequestDir);
        var file = Path.Combine(RequestDir, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json");
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(request, Json));
        File.Move(file + ".tmp", file);
        return file;
    }

    /// <summary>Nicht angenommenen Auftrag zurückziehen: sonst führt ihn die Aufgabe aus, sobald sie irgendwann wieder läuft.</summary>
    public static void Withdraw(string file)
    {
        try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Eigenes Update gescheitert? Die Aufgabe meldet „Installing“ und endet; läuft danach noch die alte Fassung, wurde das Setup nicht fertig.
    /// (Die erste Minute zählt nicht: da kann es noch arbeiten.)
    /// </summary>
    public static bool SelfUpdateFailed(AdminState? state, Version running, DateTime utcNow) =>
        state is { Phase: AdminPhase.Installing } && Versions.Parse(state.Version) is { } v && v > running
        && utcNow - state.At > TimeSpan.FromMinutes(1) && utcNow - state.At < TimeSpan.FromDays(1);

    /// <summary>Holt alle Aufträge und löscht sie; kaputte Dateien zählen nicht. Nur aus Ordnern, die Administratoren gehören.</summary>
    public static List<AdminRequest> TakeRequests() => OwnedByAdmins(DataDir) && OwnedByAdmins(RequestDir) ? TakeRequests(RequestDir) : [];

    /// <summary>
    /// Benutzer dürfen den Auftragsordner löschen und neu anlegen, auch als Verknüpfung auf einen fremden Ordner.
    /// Die Aufgabe läuft mit Adminrechten: ist der Ordner (oder DataDir) eine Verknüpfung, liest und löscht sie dort nichts.
    /// </summary>
    internal static List<AdminRequest> TakeRequests(string dir)
    {
        var list = new List<AdminRequest>();
        if (!IsPlainDir(dir) || !IsPlainDir(Path.GetDirectoryName(dir)!)) return list;
        string[] files;
        try
        {
            files = Directory.GetFiles(dir, "*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return list; // z. B. gerade neu eingerichtet
        }
        foreach (var f in files.Order(StringComparer.Ordinal))
        {
            // jede Datei einmal je Lauf, auch wenn sie sich nicht löschen lässt (schreibgeschützt, gerade offen)
            if (!Seen.Add(f)) continue;
            var r = ReadRequest(f);
            try { File.Delete(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (r is not null) list.Add(r);
        }
        return list;
    }

    private static readonly HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Liest einen Auftrag; Verknüpfungen nicht, und die Größe zählt am geöffneten Handle (auch bei festen Links).</summary>
    private static AdminRequest? ReadRequest(string file)
    {
        try
        {
            if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) return null;
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length >= 4096) return null;
            var r = JsonSerializer.Deserialize<AdminRequest>(fs, Json);
            var apps = r?.Apps?.Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            return apps is { Count: > 0 } ? new AdminRequest { Apps = apps, German = r!.German } : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Hält nur die laufende Admin-Aufgabe; so sieht die Oberfläche, ob sie gerade an etwas arbeitet.</summary>
    public const string MutexName = @"Global\GimboUpdater.Admin";

    /// <summary>Läuft die Admin-Aufgabe gerade (in irgendeiner Sitzung)?</summary>
    public static bool TaskRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(MutexName, out var m)) return false;
            m.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true; // gehört SYSTEM: es gibt ihn, also läuft sie
        }
    }

    private static bool IsPlainDir(string dir)
    {
        try
        {
            var info = new DirectoryInfo(dir);
            return info.Exists && !info.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static Dictionary<string, AdminState> ReadStatus()
    {
        try
        {
            if (File.Exists(StatusFile))
            {
                using var fs = OpenShared(StatusFile);
                return JsonSerializer.Deserialize<Dictionary<string, AdminState>>(fs, Json)
                       ?? new Dictionary<string, AdminState>(StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
        }
        return new Dictionary<string, AdminState>(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly SecurityIdentifier Admins = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    private static bool OwnedByAdmins(string dir)
    {
        try
        {
            var owner = new DirectoryInfo(dir).GetAccessControl().GetOwner(typeof(SecurityIdentifier));
            return owner == Admins || owner == LocalSystem;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SystemException)
        {
            return false;
        }
    }

    /// <summary>
    /// Im Prozess mit Adminrechten (Register): Datenordner und Auftragsordner gehören Administratoren und haben eigene, nicht
    /// geerbte Rechte. Hat ein Benutzer einen davon vorher angelegt (in ProgramData darf er das) oder durch eine Verknüpfung
    /// ersetzt, wird er beiseitegeschoben und neu angelegt; sonst könnte er ihn später gegen eine Verknüpfung tauschen.
    /// </summary>
    internal static void SecureFolders()
    {
        // nie Rechte auf einen bestehenden Ordner setzen, deren Vererbung über Verknüpfungen darin auf fremde Dateien wirken könnte:
        // schon gesicherte Ordner bleiben, wie sie sind, alles andere wird frisch angelegt
        Claim(DataDir, DataAcl());
        Claim(RequestDir, RequestAcl());
    }

    /// <summary>
    /// Danach ist <paramref name="dir"/> ein echter Ordner, der Administratoren gehört und eigene Rechte hat; den kann kein Benutzer
    /// mehr ersetzen. Ist er das schon, bleibt er unberührt (so stört auch ein offenes Fenster darin nicht). Sonst wird er
    /// beiseitegeschoben und gleich mit <paramref name="acl"/> neu angelegt; legt ein Benutzer ihn dazwischen selbst an,
    /// bricht das Einrichten ab.
    /// </summary>
    private static void Claim(string dir, DirectorySecurity acl)
    {
        var info = new DirectoryInfo(dir);
        if (info.Exists && !info.Attributes.HasFlag(FileAttributes.ReparsePoint) && OwnedByAdmins(dir) && info.GetAccessControl().AreAccessRulesProtected)
            return;
        if (info.Exists || File.Exists(dir))
        {
            // Verschieben geht immer (Administratoren dürfen in ProgramData löschen). Gelöscht wird nur, was leer ist:
            // rekursiv in einem Baum, den ein Benutzer gebaut hat, ließe sich das Löschen über Verknüpfungen umlenken
            var aside = dir + ".alt-" + Guid.NewGuid().ToString("N")[..8];
            if (info.Exists) Directory.Move(dir, aside);
            else File.Move(dir, aside);
            try
            {
                if (info.Exists) Directory.Delete(aside, false);
                else File.Delete(aside);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
        new DirectoryInfo(dir).Create(acl);
        info = new DirectoryInfo(dir);
        if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint) || !OwnedByAdmins(dir))
            throw new SecurityException($"{dir} could not be secured.");
    }

    private static DirectorySecurity Protected()
    {
        var acl = new DirectorySecurity();
        acl.SetOwner(Admins);
        acl.SetAccessRuleProtection(true, false);
        foreach (var sid in new[] { LocalSystem, Admins })
            acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        return acl;
    }

    private static readonly SecurityIdentifier Users = new(WellKnownSidType.BuiltinUsersSid, null);

    /// <summary>Datenordner: Benutzer dürfen nur lesen.</summary>
    internal static DirectorySecurity DataAcl()
    {
        var acl = Protected();
        acl.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.ReadAndExecute, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        return acl;
    }

    /// <summary>Auftragsordner: Benutzer dürfen Dateien anlegen und die eigenen ändern, den Ordner aber weder löschen noch umbenennen.</summary>
    internal static DirectorySecurity RequestAcl()
    {
        var acl = Protected();
        acl.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.ReadAndExecute | FileSystemRights.CreateFiles, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null), FileSystemRights.FullControl, InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));
        return acl;
    }

    /// <summary>Lesen, ohne der Aufgabe das Ersetzen der Datei zu versperren (die Oberfläche liest jede halbe Sekunde).</summary>
    internal static FileStream OpenShared(string file) => new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static readonly object StatusLock = new();

    /// <summary>Schreibt den Stand einer App. Klappt es auch nach einigen Versuchen nicht, geht nur diese Meldung verloren, nie die Installation.</summary>
    public static void WriteStatus(string repo, AdminState state)
    {
        lock (StatusLock)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var all = ReadStatus();
                    state.At = DateTime.UtcNow;
                    all[repo] = state;
                    // alte Einträge (über einen Tag) fallen weg
                    foreach (var k in all.Where(kv => kv.Value.At < DateTime.UtcNow.AddDays(-1)).Select(kv => kv.Key).ToList()) all.Remove(k);
                    var tmp = StatusFile + ".tmp";
                    File.WriteAllText(tmp, JsonSerializer.Serialize(all, Json));
                    File.Move(tmp, StatusFile, true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt >= 10) return;
                    Thread.Sleep(100);
                }
            }
        }
    }

    /// <summary>Legt die Aufgabe an (läuft selbst mit Adminrechten, z. B. aus dem Setup).</summary>
    public static void Register(string exe)
    {
        if (!ExeIsProtected(exe)) throw new SecurityException("Gimbo Updater must be installed under Program Files to register the admin task.");
        SecureFolders();
        var xml = TaskXml(exe);
        // nicht in TEMP: dort könnte ein Programm des Benutzers die Datei tauschen, bevor schtasks sie liest
        var file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exe))!, $"task-{Guid.NewGuid():N}.xml");
        File.WriteAllText(file, xml, System.Text.Encoding.Unicode);
        try
        {
            var code = Schtasks($"/create /tn \"{TaskName}\" /xml \"{file}\" /f");
            if (code != 0) throw new InvalidOperationException($"schtasks /create: exit code {code}");
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    public static void Unregister() => Schtasks($"/delete /tn \"{TaskName}\" /f");

    /// <summary>
    /// Kein Auslöser: die Aufgabe läuft nur, wenn die Oberfläche sie startet; Prozess ohne Fenster, höchstens eine Stunde.
    /// Als SYSTEM, nicht im Benutzerkonto: dessen Umgebungsvariablen (HKCU\Environment) darf jedes Programm des Kontos setzen
    /// und so eine DLL in den Prozess mit Adminrechten laden lassen.
    /// Angemeldete Benutzer dürfen die Aufgabe lesen und starten, ändern dürfen sie nur Administratoren.
    /// </summary>
    public static string TaskXml(string exe) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Author>Gimbo Updater</Author>
            <Description>Installiert signierte Updates von Gimbo-Apps unter „Programme“, wenn Gimbo Updater darum bittet.</Description>
            <SecurityDescriptor>D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;AU)</SecurityDescriptor>
          </RegistrationInfo>
          <Principals>
            <Principal id="Author">
              <UserId>S-1-5-18</UserId>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>Queue</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <AllowHardTerminate>true</AllowHardTerminate>
            <StartWhenAvailable>false</StartWhenAvailable>
            <AllowStartOnDemand>true</AllowStartOnDemand>
            <Enabled>true</Enabled>
            <Hidden>true</Hidden>
            <ExecutionTimeLimit>PT1H</ExecutionTimeLimit>
            <Priority>7</Priority>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>"{SecurityElement.Escape(exe)}"</Command>
              <Arguments>{RunArg}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;

    private static int Schtasks(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            if (p is null) return -1;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            return p.WaitForExit(30000) ? p.ExitCode : -1;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return -1;
        }
    }
}
