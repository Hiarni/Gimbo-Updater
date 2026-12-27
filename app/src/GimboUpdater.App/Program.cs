using System.Runtime.CompilerServices;
using GimboUpdater.Core.Admin;

namespace GimboUpdater.App;

/// <summary>
/// Eigener Einstieg vor WPF. Die portable Fassung (eine einzige EXE) entpackt ihre WPF-DLLs in den TEMP-Ordner dessen, der sie
/// startet, und WPF lädt sie schon vor OnStartup. Als SYSTEM ist das unter Windows 10 C:\Windows\Temp, wo jeder Benutzer Ordner
/// anlegen darf. Darum lehnt die portable Fassung Admin-Aufgabe und Einrichten ab, bevor irgendetwas von WPF startet.
/// Nur das Setup liefert die DLLs neben der EXE unter Programme.
/// </summary>
public static class Program
{
#if PORTABLE
    public const bool Portable = true;
#else
    public const bool Portable = false;
#endif

    /// <summary>Exitcode, wenn die portable Fassung als Admin-Aufgabe gestartet wird.</summary>
    public const int RefusedPortable = 2;

    [STAThread]
    public static int Main(string[] args)
    {
        if (Portable && (args.Contains(AdminBridge.RunArg) || args.Contains(AdminBridge.RegisterArg))) return RefusedPortable;
        return Run(args.Any(AdminBridge.IsTaskArg));
    }

    // eigene Methode: WPF-Typen erst hier, nach der Prüfung
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(bool task)
    {
        var app = new App();
        // Aufgaben ohne Oberfläche (als SYSTEM oder erhöht) brauchen keine Stile: App.OnStartup beendet sie gleich wieder
        if (!task) app.InitializeComponent();
        return app.Run();
    }
}
