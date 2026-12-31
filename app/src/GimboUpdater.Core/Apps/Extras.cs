using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Apps;

public enum ExtraGroup
{
    Android,
    Tv,
    Extension,
}

/// <summary>
/// Weiterer Download ohne Update durch den Updater: Android-Apps, Erweiterungen. Wird nur gespeichert, nie ausgeführt.
/// </summary>
/// <param name="AssetPattern">Regex für die Datei unter den Release-Dateien.</param>
/// <param name="Icon">Name des eingebauten Symbols unter Assets/apps (ohne .png).</param>
public sealed record ExtraInfo(
    string Repo,
    string NameDe,
    string NameEn,
    ExtraGroup Group,
    string AssetPattern,
    string DescDe,
    string DescEn,
    string Icon)
{
    public string Owner => "Hiarni";
    public string Name => L.German ? NameDe : NameEn;
    public string Description => L.German ? DescDe : DescEn;
    public Uri RepoUrl => new($"https://github.com/{Owner}/{Repo}");
}

/// <param name="VersionText">null, wenn der Tag keine Versionsnummer trägt.</param>
public sealed record ExtraRelease(string? VersionText, ReleaseAsset Asset, Uri PageUrl);

public static class Extras
{
    /// <summary>Alles Öffentliche mit Releases, das keine Windows-App aus <see cref="Catalog"/> ist. Neue Repos hier eintragen.</summary>
    public static readonly IReadOnlyList<ExtraInfo> All =
    [
        new("Gimbo-Calendar", "Gimbo Kalender", "Gimbo Calendar", ExtraGroup.Android, @"^Gimbo-Calendar-\d+\.\d+\.\d+\.apk$",
            "Kalender mit Schichtplan, Aufgaben und Widgets.", "Calendar with shift plan, tasks and widgets.", "Gimbo-Calendar"),
        new("Gimbo-Gallery", "Gimbo Galerie", "Gimbo Gallery", ExtraGroup.Android, @"^Gimbo-Gallery-\d+\.\d+\.\d+\.apk$",
            "Fotos und Videos mit Editor und Aussortieren.", "Photos and videos with an editor and sorting out.", "Gimbo-Gallery"),
        new("Gimbo-Air", "Gimbo Air", "Gimbo Air", ExtraGroup.Android, @"^Gimbo-Air-v\d+\.\d+\.\d+\.apk$",
            "Das Gegenstück zu Gimbo Air am PC.", "The counterpart to Gimbo Air on your PC.", "Gimbo-Air-Android"),
        new("Gimbo-Home", "Gimbo Home", "Gimbo Home", ExtraGroup.Android, @"^Gimbo-Home-v\d+\.\d+\.\d+\.apk$",
            "Schlanker Launcher ohne Werbung und Konto.", "Lean launcher, no ads, no account.", "Gimbo-Home"),
        new("Gimbo-Weather", "Gimbo Weather", "Gimbo Weather", ExtraGroup.Android, @"^Gimbo-Weather-v\d+\.\d+\.\d+\.apk$",
            "Wetter mit Radar, Stürmen und Widgets.", "Weather with radar, storms and widgets.", "Gimbo-Weather"),
        new("Gimbo-Auth", "Gimbo Auth", "Gimbo Auth", ExtraGroup.Android, @"^Gimbo-Auth-v\d+\.\d+\.\d+\.apk$",
            "Zwei-Faktor-Codes, verschlüsselt und offline.", "Two-factor codes, encrypted and offline.", "Gimbo-Auth"),
        new("WiFi-Disabler", "WiFi-Disabler", "WiFi-Disabler", ExtraGroup.Android, @"^WiFi-Disabler-v\d+\.\d+\.\d+\.apk$",
            "Schaltet WLAN bei gewählten Netzen aus.", "Turns Wi-Fi off on networks you chose.", "WiFi-Disabler"),
        new("Gimbo-Launcher", "Gimbo Launcher", "Gimbo Launcher", ExtraGroup.Tv, @"^Gimbo-Launcher-v\d+\.\d+\.\d+\.apk$",
            "Ruhige Startseite für Fire TV.", "A calm home screen for Fire TV.", "Gimbo-Launcher"),
        new("Ephyro", "Ephyro", "Ephyro", ExtraGroup.Tv, @"^Ephyro-v\d+\.\d+\.\d+\.apk$",
            "Jellyfin auf dem Fernseher.", "Jellyfin on your TV.", "Ephyro"),
        new("Rainmeter-Sonder", "Sonder für Rainmeter", "Sonder for Rainmeter", ExtraGroup.Extension, @"^Sonder-v\d+\.\d+\.\d+\.rmskin$",
            "Desktop-Theme mit Wetter, Radar und Warnungen.", "Desktop theme with weather, radar and warnings.", "Rainmeter-Sonder"),
        new("FluentBird", "FluentBird", "FluentBird", ExtraGroup.Extension, @"^FluentBird-v\d+\.\d+\.\d+\.zip$",
            "Thunderbird im Look von Windows 11.", "Windows 11 look for Thunderbird.", "FluentBird"),
        new("GMod-Server-Sounds", "GMod Server Sounds", "GMod Server Sounds", ExtraGroup.Extension, @"^serversounds-\d+\.\d+\.\d+\.zip$",
            "ULX-Addon für Garry's Mod.", "ULX addon for Garry's Mod.", "GMod-Server-Sounds"),
        new("FACommands", "FACommands", "FACommands", ExtraGroup.Extension, @"^FACommands\.dll$",
            "Plugin für TShock (Terraria).", "Plugin for TShock (Terraria).", "FACommands"),
    ];
}
