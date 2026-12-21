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
}
