using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Apps;

/// <summary>Eine Gimbo-App für Windows, wie sie installiert wird und wo ihre Releases liegen.</summary>
/// <param name="Repo">GitHub-Repo unter <see cref="Owner"/>; dient auch als Kennung in Einstellungen und Aufträgen.</param>
/// <param name="UninstallKey">Unterschlüssel unter …\Uninstall (Inno: „{AppId}_is1“; MSI: Anzeigename, siehe <see cref="Msi"/>).</param>
/// <param name="ExeNames">Name der EXE im Programmordner, ältere Namen danach.</param>
/// <param name="SetupPattern">Regex für das Setup unter den Release-Dateien.</param>
/// <param name="SilentArgs">Parameter für ein stilles Update mit dem Setup.</param>
/// <param name="PerMachine">Installiert nach „Programme“ (Update braucht Adminrechte).</param>
public sealed record AppInfo(
    string Repo,
    string NameDe,
    string NameEn,
    string UninstallKey,
    string[] ExeNames,
    string SetupPattern,
    string SilentArgs,
    bool PerMachine,
    string DescDe,
    string DescEn,
    string Color)
{
    public string Owner => "Hiarni";
    public string Name => L.German ? NameDe : NameEn;
    public string Description => L.German ? DescDe : DescEn;
    public Uri RepoUrl => new($"https://github.com/{Owner}/{Repo}");
    public bool IsSelf => Repo == Catalog.SelfRepo;

    /// <summary>Regex für die portable ZIP unter den Release-Dateien (leer: keine).</summary>
    public string PortablePattern { get; init; } = "";

    /// <summary>Parameter beim Wiederstarten nach einem Update: Apps, die nur im Infobereich sitzen, öffnen sonst ihre Einstellungen.</summary>
    public string RestartArgs { get; init; } = "";

    /// <summary>
    /// Setup ist ein MSI-Paket: Windows Installer führt es aus, und sein Eintrag unter …\Uninstall heißt mit jeder Version anders
    /// (ProductCode). Gesucht wird er deshalb über den Anzeigenamen in <see cref="UninstallKey"/>.
    /// </summary>
    public bool Msi { get; init; }
}

public static class Catalog
{
    public const string SelfRepo = "Gimbo-Updater";

    /// <summary>Inno Setup still: keine Fenster, kein Neustart, laufende Fassung schließen (Restart Manager), nicht selbst wieder starten.</summary>
    public const string InnoSilent = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /NORESTARTAPPLICATIONS";

    private static string Setup(string repo) => $@"^{repo}-Setup-v\d+\.\d+\.\d+\.exe$";

    /// <summary>Portable ZIP: „&lt;Repo&gt;-v1.2.3.zip“ oder „…-Portable-win-x64.zip“, nie die „Update-…“-Pakete.</summary>
    private static string Portable(string repo) => $@"^{repo}-v\d+\.\d+\.\d+(-Portable-win-x64)?\.zip$";

    private static AppInfo Inno(string repo, string de, string en, string appId, string[] exe, bool perMachine, string descDe, string descEn, string color, string extra = "") =>
        new(repo, de, en, $"{{{appId}}}_is1", exe, Setup(repo), (InnoSilent + " " + extra).Trim(), perMachine, descDe, descEn, color) { PortablePattern = Portable(repo) };

    /// <summary>Alle Windows-Apps der Familie. Neue Apps hier eintragen (AppId aus der .iss, nie ändern).</summary>
    public static readonly IReadOnlyList<AppInfo> All =
    [
        Inno("Gimbo-Backup", "Gimbo Backup", "Gimbo Backup", "580A5BD9-9243-4696-B1CD-395281A04487", ["Gimbo Backup.exe", "GimboBackup.exe"], true,
            "Sichert Windows und deine Ordner in einem Programm.", "Backs up Windows and your folders in one program.", "#468CF5"),
        Inno("Gimbo-Converter", "Gimbo Konverter", "Gimbo Converter", "0B754D3C-424C-4649-A3A4-B46C0DAE1822", ["Gimbo Converter.exe", "Gimbo Konverter.exe"], false,
            "Macht Film- und Serienbibliotheken kleiner, ohne sichtbaren Qualitätsverlust.", "Shrinks movie and TV libraries without visible quality loss.", "#F05C60"),
        Inno("Gimbo-Defragger", "Gimbo Defragger", "Gimbo Defragger", "6F8941C1-033D-4F16-AFE7-988FF9C15F78", ["Gimbo Defragger.exe", "GimboDefragger.exe"], true,
            "Defragmentiert Laufwerke, gemacht für HDDs, schonend für SSDs.", "Defragments drives, made for HDDs, gentle on SSDs.", "#ECB828"),
        Inno("Gimbo-Wall", "Gimbo Wall", "Gimbo Wall", "5044DAB7-1127-4A6D-8FF9-42E1027A7276", ["GimboWall.exe"], true,
            "Firewall, die fragt, bevor ein Programm ins Internet geht.", "A firewall that asks before an app goes online.", "#807CFC", "/GWUPDATE=1"),
        Inno("Gimbo-Viewer", "Gimbo Viewer", "Gimbo Viewer", "6F1C2B7E-3D4A-4E8B-9C2F-6A7B8C9D0E1F", ["GimboViewer.exe"], false,
            "Bilder, Videos und Musik in einem schlanken, sehr schnellen Fenster.", "Pictures, videos and music in one lean, very fast window.", "#D2467D"),
        Inno("Gimbo-Air", "Gimbo Air", "Gimbo Air", "BD2D938E-61DB-44A1-9D2D-66B7B7E4F171", ["Gimbo Air.exe"], false,
            "Ein Ordner am PC und am Handy, nur im eigenen WLAN.", "One folder on PC and phone, only on your own Wi-Fi.", "#3CB0D2") with { RestartArgs = "--tray" },
        Inno("Gimbo-Covery", "Gimbo Covery", "Gimbo Covery", "75A89F7C-1CC6-4609-8A55-E4E414F1069E", ["Gimbo Covery.exe"], true,
            "Holt gelöschte Dateien von Laufwerken, Speicherkarten und Handys zurück.", "Brings back deleted files from drives, memory cards and phones.", "#FF8A6E"),
        Inno("Gimbo-Audioman", "Gimbo Audioman", "Gimbo Audioman", "6C6D0022-A522-4F8C-B35D-AD8BD45243D4", ["Gimbo Audioman.exe"], false,
            "Räumt Musiksammlungen auf: Tags, Cover, Namen und Formate.", "Tidies up music collections: tags, covers, names and formats.", "#88BD25"),
        Inno("Gimbo-Shot", "Gimbo Shot", "Gimbo Shot", "B7F2F802-D71F-40CD-AC55-5D2B8859C2E8", ["Gimbo Shot.exe"], false,
            "Nimmt den Bildschirm als Bild oder Video auf, mit Editor und Texterkennung.", "Captures your screen as image or video, with editor and text recognition.", "#C8794C") with { RestartArgs = "--tray" },
        Inno("Gimbo-Start", "Gimbo Start", "Gimbo Start", "B7C41E52-90D3-4F6A-8E1B-3A5D72C9F014", ["GimboStart.exe"], false,
            "Eigenes Startmenü für Windows 11 mit eigenem Symbol auf der Taskleiste.", "A start menu of its own for Windows 11, with its own taskbar icon.", "#C8963C") with { RestartArgs = "--autostart" },
        Inno("Gimbo-Locker", "Gimbo Locker", "Gimbo Locker", "B5CD794F-32BE-450D-A795-47A73BE1A9D8", ["GimboLocker.exe"], true,
            "Sperrt BitLocker-Laufwerke mit einem Klick.", "Locks BitLocker drives with one click.", "#96A6BD"),
        new("Gimbo-Stats", "Gimbo Stats", "Gimbo Stats", "GimboStats", ["GimboStats.exe"], @"^GimboStats-Setup-\d+\.\d+\.\d+-x64\.exe$", "/verysilent", false,
            "CPU, GPU, Speicher, Netz und Temperaturen in der Taskleiste.", "CPU, GPU, memory, network and temperatures in your taskbar.", "#3CBE64")
            { PortablePattern = @"^GimboStats-\d+\.\d+\.\d+-x64\.zip$" },
        Inno("GUI-for-IPBan", "GUI für IPBan", "GUI for IPBan", "5AE82F8B-DAE6-41E4-90FA-8D6E76E370C4", ["GuiForIPBan.exe"], true,
            "Oberfläche für IPBan: sehen, was gesperrt ist, und alles einstellen.", "A front end for IPBan: see what is blocked and set everything up.", "#5B6CFF"),
        Inno("Materialmanager", "Materialmanager", "Materialmanager", "ABC32CDF-0B4E-4544-AD56-6405CECEA11C", ["Materialmanager.exe"], false,
            "Filament, Modelle und Bambu-Lab-Drucker an einem Ort.", "Filament, models and Bambu Lab printers in one place.", "#F2A33A"),
        new("Steam-Art-Manager", "Steam Art Manager", "Steam Art Manager", "Steam Art Manager", ["steam-art-manager.exe"], @"^Steam\.Art\.Manager_\d+\.\d+\.\d+_x64_en-US\.msi$", "/qn /norestart", true,
            "Cover, Hintergründe, Logos und Symbole für die Steam-Bibliothek.", "Covers, heroes, logos and icons for your Steam library.", "#1A9FFF")
            { Msi = true },
        new("Green-Curve", "Green Curve", "Green Curve", "Green Curve", ["greencurve.exe"], @"^greencurve-\d+\.\d+\.\d+-windows-x64-setup\.exe$", "/S --no-launch", true,
            "Spannungs- und Taktkurve von NVIDIA-Grafikkarten anpassen.", "Adjust the voltage and clock curve of NVIDIA graphics cards.", "#76B900")
            { PortablePattern = @"^greencurve-\d+\.\d+\.\d+-windows-x64\.7z$" },
        Inno(SelfRepo, "Gimbo Updater", "Gimbo Updater", "6409ABE4-5BC3-466D-BDD3-4B7094E34768", ["Gimbo Updater.exe"], true,
            "Hält alle Gimbo-Apps auf dem PC aktuell.", "Keeps every Gimbo app on your PC up to date.", "#14B8C4"),
    ];

    public static AppInfo? Find(string repo) => All.FirstOrDefault(a => a.Repo.Equals(repo, StringComparison.OrdinalIgnoreCase));
}
