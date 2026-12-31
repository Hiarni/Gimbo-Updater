using System.Diagnostics;
using GimboUpdater.Core.Util;
using Microsoft.Win32;

namespace GimboUpdater.Core.Apps;

/// <summary>Eine installierte Kopie: Version aus dem Uninstall-Eintrag (oder der neueren EXE), Ordner und EXE.</summary>
/// <param name="PerMachine">Eintrag unter HKLM (Programme, Update braucht Adminrechte).</param>
public sealed record Installed(Version Version, string? Folder, string? Exe, bool PerMachine)
{
    public string VersionText => Versions.Text(Version);
}

/// <summary>Findet installierte Gimbo-Apps über ihren Eintrag unter „Apps &amp; Features“ (Uninstall-Schlüssel).</summary>
public static class Detector
{
    private const string UninstallRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";

    public static Installed? Find(AppInfo app)
    {
        foreach (var (hive, view, perMachine) in new[]
                 {
                     (RegistryHive.LocalMachine, RegistryView.Registry64, true),
                     (RegistryHive.LocalMachine, RegistryView.Registry32, true),
                     (RegistryHive.CurrentUser, RegistryView.Default, false),
                 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = root.OpenSubKey(UninstallRoot);
                if (uninstall is not null && Under(uninstall, app, perMachine) is { } found) return found;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
            }
        }
        return null;
    }

    /// <summary>Die App unter einem geöffneten Uninstall-Schlüssel; bei mehreren MSI-Einträgen (Rest einer alten Fassung) der neueste.</summary>
    internal static Installed? Under(RegistryKey uninstall, AppInfo app, bool perMachine)
    {
        if (!app.Msi)
        {
            using var key = uninstall.OpenSubKey(app.UninstallKey);
            return key is null ? null : FromKey(key, app, perMachine);
        }
        Installed? best = null;
        foreach (var name in uninstall.GetSubKeyNames())
        {
            if (!Guid.TryParseExact(name, "B", out _)) continue; // MSI-Einträge heißen nach dem ProductCode
            try
            {
                using var key = uninstall.OpenSubKey(name);
                if (key?.GetValue("WindowsInstaller") is not 1 || key.GetValue("DisplayName") as string != app.UninstallKey) continue;
                if (FromKey(key, app, perMachine) is { } found && (best is null || found.Version > best.Version)) best = found;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // Eintrag eines anderen Programms, gesperrt oder gerade gelöscht
            }
        }
        return best;
    }

    private static Installed? FromKey(RegistryKey key, AppInfo app, bool perMachine)
    {
        string? Get(string name) => key.GetValue(name) as string;
        return FromValues(app, Get("DisplayVersion"), Get("InstallLocation"), Get("DisplayIcon"), perMachine, File.Exists, ExeVersion);
    }

    /// <summary>
    /// Aus den Werten des Eintrags; die EXE zuerst im Programmordner unter ihren bekannten Namen, sonst das Symbol des Eintrags.
    /// Ist die EXE neuer als der Eintrag, gilt sie: Gimbo Air und Gimbo Shot tauschen beim eigenen Update nur die EXE, der Eintrag bleibt alt.
    /// </summary>
    public static Installed? FromValues(AppInfo app, string? displayVersion, string? installLocation, string? displayIcon, bool perMachine, Func<string, bool> exists,
        Func<string, string?>? exeVersion = null)
    {
        if (Versions.Parse(displayVersion) is not { } version) return null;
        var icon = IconPath(displayIcon);
        var folder = string.IsNullOrWhiteSpace(installLocation) ? (icon is null ? null : Path.GetDirectoryName(icon)) : installLocation.Trim().Trim('"').TrimEnd('\\');
        string? exe = null;
        if (folder is not null)
            exe = app.ExeNames.Select(n => Path.Combine(folder, n)).FirstOrDefault(exists);
        if (exe is null && icon is not null && icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && exists(icon)) exe = icon;
        if (exe is not null && Versions.Parse(exeVersion?.Invoke(exe)) is { } real && real > version) version = real;
        return new Installed(version, folder, exe, perMachine);
    }

    private static string? ExeVersion(string exe)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(exe).ProductVersion;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>„"C:\…\App.exe",0“ → C:\…\App.exe</summary>
    public static string? IconPath(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon)) return null;
        var s = displayIcon.Trim();
        if (s.StartsWith('"'))
        {
            var end = s.IndexOf('"', 1);
            return end > 1 ? s[1..end] : null;
        }
        var comma = s.LastIndexOf(',');
        if (comma > 0 && int.TryParse(s[(comma + 1)..].Trim(), out _)) s = s[..comma];
        return s.Trim();
    }
}
