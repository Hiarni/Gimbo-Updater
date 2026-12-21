using System.Net;
using System.Runtime.InteropServices;

namespace GimboUpdater.Core.Admin;

/// <summary>
/// Proxy für die Admin-Aufgabe: sie läuft als SYSTEM und kennt den Proxy aus dem Benutzerkonto nicht. Ist für Windows einer
/// eingestellt (<c>netsh winhttp set/import proxy</c>), nimmt sie diesen.
/// </summary>
public static class MachineProxy
{
    public static IWebProxy? Get()
    {
        var info = default(ProxyInfo);
        try
        {
            if (!WinHttpGetDefaultProxyConfiguration(ref info) || info.AccessType != 3 /* WINHTTP_ACCESS_TYPE_NAMED_PROXY */) return null;
            return Create(Marshal.PtrToStringUni(info.Proxy), Marshal.PtrToStringUni(info.Bypass));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
        finally
        {
            if (info.Proxy != IntPtr.Zero) GlobalFree(info.Proxy);
            if (info.Bypass != IntPtr.Zero) GlobalFree(info.Bypass);
        }
    }

    /// <summary>„host:port“ oder „http=a:80;https=b:443“ (dann der für https); Ausnahmen getrennt mit ; oder Leerzeichen.</summary>
    internal static WebProxy? Create(string? proxy, string? bypass)
    {
        if (string.IsNullOrWhiteSpace(proxy)) return null;
        var entries = proxy.Split([';', ' '], StringSplitOptions.RemoveEmptyEntries);
        var pick = entries.FirstOrDefault(e => e.StartsWith("https=", StringComparison.OrdinalIgnoreCase))
                   ?? entries.FirstOrDefault(e => !e.Contains('='))
                   ?? entries.FirstOrDefault(e => e.StartsWith("http=", StringComparison.OrdinalIgnoreCase));
        if (pick is null) return null;
        var host = pick.Contains('=') ? pick[(pick.IndexOf('=') + 1)..] : pick;
        if (!Uri.TryCreate(host.Contains("://") ? host : "http://" + host, UriKind.Absolute, out var uri)) return null;
        var list = (bypass ?? "").Split([';', ' '], StringSplitOptions.RemoveEmptyEntries);
        // WebProxy vergleicht mit „https://host“ (samt Schema, mit Port): Muster entsprechend weiten
        return new WebProxy(uri)
        {
            BypassProxyOnLocal = list.Any(b => b.Equals("<local>", StringComparison.OrdinalIgnoreCase)),
            BypassList = list.Where(b => !b.StartsWith('<'))
                .Select(b => "^(?:[a-z]+://)?" + System.Text.RegularExpressions.Regex.Escape(b).Replace(@"\*", ".*") + "(?::\\d+)?$").ToArray(),
            // Proxy mit Anmeldung (NTLM/Kerberos): das Computerkonto, nur gegenüber dem Proxy
            UseDefaultCredentials = true,
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProxyInfo
    {
        public uint AccessType;
        public IntPtr Proxy;
        public IntPtr Bypass;
    }

    [DllImport("winhttp.dll", SetLastError = true)]
    private static extern bool WinHttpGetDefaultProxyConfiguration(ref ProxyInfo info);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr mem);
}
