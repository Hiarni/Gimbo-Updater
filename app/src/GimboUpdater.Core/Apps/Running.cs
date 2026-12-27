using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GimboUpdater.Core.Apps;

/// <summary>Läuft eine App gerade? Vergleicht den vollen Pfad der Prozesse (auch solcher mit Adminrechten) mit dem Programmordner.</summary>
public static class Running
{
    public static bool Is(AppInfo app, Installed? inst) => Pids(app, inst).Count > 0;

    public static List<int> Pids(AppInfo app, Installed? inst)
    {
        var list = new List<int>();
        if (inst?.Folder is not { Length: > 0 } folder) return list;
        var dir = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        foreach (var exe in app.ExeNames)
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                using (p)
                {
                    if (p.Id == Environment.ProcessId) continue;
                    var path = ImagePath(p.Id);
                    if (path is not null && path.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) list.Add(p.Id);
                }
            }
        }
        return list;
    }

    /// <summary>
    /// Bittet die App, sich zu beenden, wie Windows beim Abmelden (Restart Manager, ohne Zwang: wer nicht will, bleibt offen).
    /// Für die Admin-Aufgabe: die läuft als SYSTEM in einer anderen Sitzung und kann Fenster des Benutzers nicht erreichen.
    /// </summary>
    /// <returns>true, wenn danach keine Instanz mehr läuft.</returns>
    public static bool Close(AppInfo app, Installed? inst, TimeSpan wait)
    {
        var files = Pids(app, inst).Select(ImagePath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) return true;
        if (RmStartSession(out var session, 0, new StringBuilder(64)) != 0) return false;
        try
        {
            if (RmRegisterResources(session, (uint)files.Length, files, 0, IntPtr.Zero, 0, null) != 0) return false;
            RmShutdown(session, 0, IntPtr.Zero);
        }
        finally
        {
            RmEndSession(session);
        }
        var until = DateTime.UtcNow + wait;
        while (Is(app, inst))
        {
            if (DateTime.UtcNow > until) return false;
            Thread.Sleep(250);
        }
        return true;
    }

    /// <summary>Beendet alle anderen Instanzen genau dieser EXE (Deinstallation); gleichnamige Programme in anderen Ordnern bleiben.</summary>
    public static void End(string exe)
    {
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            using (p)
            {
                if (p.Id == Environment.ProcessId || !string.Equals(ImagePath(p.Id), exe, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // schon beendet
                }
            }
    }

    public static string? ImagePath(int pid)
    {
        var h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString(0, size) : null;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint session, int flags, StringBuilder key);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(uint session, uint files, string[] fileNames, uint apps, IntPtr applications, uint services, string[]? serviceNames);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmShutdown(uint session, uint flags, IntPtr status);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint session);
}
