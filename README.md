<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="README.en.md">English</a>

<img src="docs/icon.png" width="112" alt="Gimbo Updater">

# Gimbo Updater

**Hält alle Gimbo-Apps auf dem PC aktuell, still aus dem Infobereich.**

Findet installierte Gimbo-Apps · sucht regelmäßig nach Updates · installiert auf Klick oder automatisch · nur mit Gimbo-Signatur · zeigt weitere Gimbo-Apps

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Updater?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![Lizenz](https://img.shields.io/badge/Lizenz-GPL--3.0-f5a623)

[**Herunterladen**](../../releases/latest) · [**Alle Versionen**](../../releases) · [**Änderungen**](CHANGELOG.md)

<sub>Windows 10/11 (64 Bit) · Setup oder portable ZIP (eine einzige EXE) · Deutsch und Englisch · hell, warm und dunkel</sub>

</div>

> [!TIP]
> **Nötig? Nein. Praktisch? Ja.**
>
> Jede Gimbo-App hat ihre eigene Update-Funktion und bleibt auch ohne Gimbo Updater aktuell. Gimbo Updater ist die Bequemlichkeit obendrauf:
>
> - **Alles auf einen Blick:** jede Gimbo-App mit Version und Update in einer Liste
> - **Gemeinsam aktualisieren:** auf Klick oder automatisch, auch Apps, die gerade nicht laufen
> - **Mehr zum Laden:** portable Versionen und Downloads für Android und Fire TV

![Übersicht mit Ring, drei Updates und dem Bestand](docs/screenshots/overview.png)

## Schnellstart

1. **Setup** (empfohlen) aus [Releases](../../releases/latest) ausführen. Es fragt einmal nach Adminrechten, danach läuft Gimbo Updater ohne und sitzt im Infobereich.
2. Die **Übersicht** zeigt, wie viele Apps aktuell sind, und darunter jedes Update. Alle Apps stehen unter **Apps**.
3. **Aktualisieren** lädt, prüft und installiert still. Wer nichts mehr anklicken will, stellt unter **Einstellungen → Updates** auf **Automatisch**.

> Bei einer SmartScreen-Warnung: *Weitere Informationen* → *Trotzdem ausführen*.

**Setup oder portabel?** Die portable ZIP enthält eine einzige EXE und braucht keine Installation. Dafür fehlt ihr zweierlei: Sie aktualisiert sich nicht selbst, und bei Apps unter [„Programme“](#apps-unter-programme) fragt Windows vor jedem Update nach.

## Funktionen

| Bereich | Was es tut |
|---|---|
| **Übersicht** | Ring mit dem Anteil aktueller Apps, alle Updates mit Gesamtgröße, Bestand und die letzten Installationen |
| **Apps** | Alles in einer Liste, gefiltert nach installiert, Updates, weitere für Windows und andere Geräte |
| **Suche** | Beim Start und dann jede Stunde bis einmal am Tag, fragt GitHub sparsam: erst die Release-Liste, die nicht gegen das GitHub-Limit zählt, die API nur nach einer Änderung |
| **Installieren** | Automatisch, nur Hinweis (Vorgabe) oder aus; auf Klick einzeln oder alle auf einmal. Eine laufende App wird erst nach dem Schließen aktualisiert, **Jetzt** schließt sie und startet sie danach wieder, Gimbo Air, Gimbo Shot und Gimbo Start still im Hintergrund |
| **Je App** | Wie eingestellt, automatisch, nur Hinweis oder ignorieren; eine Version lässt sich überspringen |
| **Neuerungen** | Aufklappbar an jedem Update, direkt aus dem Changelog der App |
| **Neue Apps** | Nicht installierte Apps für Windows mit Beschreibung; **Installieren** öffnet deren Setup |
| **Portabel** | Der ZIP-Knopf neben jeder App speichert ihre portable Version in „Downloads“, falls es eine gibt, geprüft gegen die Prüfsumme |
| **Mehr von Hiarni** | Zweite Spalte unter „Apps“ mit Apps für Android, Fire TV und Android TV und mit Erweiterungen, zum Herunterladen nach „Downloads“; samt den nicht installierten Apps in den Einstellungen abschaltbar |
| **Infobereich** | Klick zeigt eine Karte mit Updates und dem Verlauf, Rechtsklick ein Menü, Doppelklick das Fenster; startet auf Wunsch still mit Windows |
| **Meldung** | Kurz unten rechts bei neuen Versionen, je Version einmal, mit Knopf zum Installieren; auch wenn ein Update fertig oder fehlgeschlagen ist; abschaltbar |
| **Seitenleiste** | Breit mit Beschriftung oder schmal nur mit Symbolen, umschaltbar in der Leiste und in den Einstellungen |
| **Aussehen** | Design Hell, Warm oder Dunkel, oder automatisch hell und dunkel wie Windows. Fenstergröße und Lage werden gemerkt |

<p align="center">
<img src="docs/screenshots/flyout.png" width="300" alt="Karte am Infobereich">
&nbsp;
<img src="docs/screenshots/menu.png" width="250" alt="Menü im Infobereich">
&nbsp;
<img src="docs/screenshots/toast.png" width="300" alt="Meldung über neue Updates">
</p>

![Alle Apps und die Spalte „Mehr von Hiarni“](docs/screenshots/apps.png)

<p align="center">
<img src="docs/screenshots/overview-light.png" width="420" alt="Übersicht im hellen Design">
&nbsp;
<img src="docs/screenshots/overview-warm.png" width="420" alt="Übersicht im warmen Design">
</p>

<p align="center">
<img src="docs/screenshots/compact.png" width="328" alt="Schmale Seitenleiste nur mit Symbolen">
&nbsp;
<img src="docs/screenshots/settings.png" width="492" alt="Einstellungen">
</p>

## Welche Apps

| App | Wofür |
|---|---|
| **[Gimbo Backup](https://github.com/Hiarni/Gimbo-Backup)** | Sichert Windows und deine Ordner in einem Programm. |
| **[Gimbo Konverter](https://github.com/Hiarni/Gimbo-Converter)** | Macht Film- und Serienbibliotheken kleiner, ohne sichtbaren Qualitätsverlust. |
| **[Gimbo Defragger](https://github.com/Hiarni/Gimbo-Defragger)** | Defragmentiert Laufwerke, gemacht für HDDs, schonend für SSDs. |
| **[Gimbo Wall](https://github.com/Hiarni/Gimbo-Wall)** | Firewall, die fragt, bevor ein Programm ins Internet geht. |
| **[Gimbo Viewer](https://github.com/Hiarni/Gimbo-Viewer)** | Bilder, Videos und Musik in einem schlanken, sehr schnellen Fenster. |
| **[Gimbo Air](https://github.com/Hiarni/Gimbo-Air)** | Ein Ordner am PC und am Handy, nur im eigenen WLAN. |
| **[Gimbo Covery](https://github.com/Hiarni/Gimbo-Covery)** | Holt gelöschte Dateien von Laufwerken, Speicherkarten und Handys zurück. |
| **[Gimbo Audioman](https://github.com/Hiarni/Gimbo-Audioman)** | Räumt Musiksammlungen auf: Tags, Cover, Namen und Formate. |
| **[Gimbo Shot](https://github.com/Hiarni/Gimbo-Shot)** | Nimmt den Bildschirm als Bild oder Video auf, mit Editor und Texterkennung. |
| **[Gimbo Start](https://github.com/Hiarni/Gimbo-Start)** | Eigenes Startmenü für Windows 11 mit eigenem Symbol auf der Taskleiste. |
| **[Gimbo Locker](https://github.com/Hiarni/Gimbo-Locker)** | Sperrt BitLocker-Laufwerke mit einem Klick. |
| **[Gimbo Stats](https://github.com/Hiarni/Gimbo-Stats)** | CPU, GPU, Speicher, Netz und Temperaturen in der Taskleiste. |
| **[GUI für IPBan](https://github.com/Hiarni/GUI-for-IPBan)** | Oberfläche für IPBan: sehen, was gesperrt ist, und alles einstellen. |
| **[Materialmanager](https://github.com/Hiarni/Materialmanager)** | Filament, Modelle und Bambu-Lab-Drucker an einem Ort. |
| **[Steam Art Manager](https://github.com/Hiarni/Steam-Art-Manager)** | Cover, Hintergründe, Logos und Symbole für die Steam-Bibliothek. |
| **[Green Curve](https://github.com/Hiarni/Green-Curve)** | Spannungs- und Taktkurve von NVIDIA-Grafikkarten anpassen. |
| **[Gimbo Updater](https://github.com/Hiarni/Gimbo-Updater)** | Hält alle Gimbo-Apps auf dem PC aktuell. |

Erkannt wird eine App über den Eintrag ihres Setups in Windows. Eine portabel entpackte App sieht Gimbo Updater nicht.

### Mehr von Hiarni

| Download | Für | Was es ist |
|---|---|---|
| **[Gimbo Kalender](https://github.com/Hiarni/Gimbo-Calendar)** | Android | Kalender mit Schichtplan, Aufgaben und Widgets. |
| **[Gimbo Galerie](https://github.com/Hiarni/Gimbo-Gallery)** | Android | Fotos und Videos mit Editor und Aussortieren. |
| **[Gimbo Air](https://github.com/Hiarni/Gimbo-Air)** | Android | Das Gegenstück zu Gimbo Air am PC. |
| **[Gimbo Home](https://github.com/Hiarni/Gimbo-Home)** | Android | Schlanker Launcher ohne Werbung und Konto. |
| **[Gimbo Weather](https://github.com/Hiarni/Gimbo-Weather)** | Android | Wetter mit Radar, Stürmen und Widgets. |
| **[Gimbo Auth](https://github.com/Hiarni/Gimbo-Auth)** | Android | Zwei-Faktor-Codes, verschlüsselt und offline. |
| **[WiFi-Disabler](https://github.com/Hiarni/WiFi-Disabler)** | Android | Schaltet WLAN bei gewählten Netzen aus. |
| **[Gimbo Launcher](https://github.com/Hiarni/Gimbo-Launcher)** | Fire TV, Android TV | Ruhige Startseite für Fire TV. |
| **[Ephyro](https://github.com/Hiarni/Ephyro)** | Fire TV, Android TV | Jellyfin auf dem Fernseher. |
| **[Sonder für Rainmeter](https://github.com/Hiarni/Rainmeter-Sonder)** | Erweiterung | Desktop-Theme mit Wetter, Radar und Warnungen. |
| **[FluentBird](https://github.com/Hiarni/FluentBird)** | Erweiterung | Thunderbird im Look von Windows 11. |
| **[GMod Server Sounds](https://github.com/Hiarni/GMod-Server-Sounds)** | Erweiterung | ULX-Addon für Garry's Mod. |
| **[FACommands](https://github.com/Hiarni/FACommands)** | Erweiterung | Plugin für TShock (Terraria). |

Diese Dateien werden nur gespeichert, nie geöffnet oder installiert. Was keine Gimbo-Signatur trägt, ist im Tooltip als „nicht signiert“ markiert.

## Apps unter „Programme“

Backup, Defragger, Wall, Covery, Locker, GUI für IPBan, Steam Art Manager, Green Curve und Gimbo Updater selbst liegen unter „Programme“ und brauchen für ein Update Adminrechte.

Das Setup legt dafür die Aufgabe `\Gimbo Updater\Admin-Updates` an. Gimbo Updater selbst läuft ohne Adminrechte und legt in der Aufgabe nur die **Namen** der Apps ab. Die Aufgabe holt Release und Datei selbst von GitHub, prüft Signatur und Prüfsumme und installiert still. Fehlt die Aufgabe einmal, legt sie **Einstellungen → Updates → Einrichten** wieder an.

Ohne die Aufgabe (portable ZIP) fragt Windows bei jedem solchen Update nach, darum installiert „Automatisch“ diese Apps dann nicht von selbst, sondern meldet sie nur.

Geht der PC nur über einen Proxy ins Internet, der allein im Benutzerkonto eingestellt ist, erreicht die Aufgabe GitHub nicht. Dann den Proxy einmal für Windows übernehmen (Eingabeaufforderung als Administrator: `netsh winhttp import proxy source=ie`).

## Darauf ist Verlass

- **Nur signierte Updates:** Installiert wird nur, wenn die Gimbo-Signatur zur Datei, zur Version und zur Prüfsumme passt. Sonst bleibt alles, wie es war.
- **Nur von GitHub:** Dateien kommen ausschließlich aus den Releases der Gimbo-Repos (`github.com/Hiarni/...`), über HTTPS. Jede geladene Datei wird gegen die Prüfsumme geprüft, die GitHub zu ihr angibt.
- **Kein Eingriff in laufende Arbeit:** Automatisch wird nur installiert, wenn die App gerade nicht läuft.
- **Adminrechte eng begrenzt:** Die Aufgabe nimmt keine Pfade, Adressen oder Befehle an, nur App-Namen aus der eingebauten Liste. Sie läuft als SYSTEM statt im Benutzerkonto, damit kein Programm des Kontos über Umgebungsvariablen eigenen Code mit Adminrechten starten kann. Starten dürfen sie angemeldete Benutzer, ändern nur Administratoren.
- **Server:** Gimbo Updater spricht nur mit GitHub: `github.com` und `api.github.com` für die Suche, `github.com` für den Download, den GitHub von seinen Dateiservern (`githubusercontent.com`) ausliefert. Kein Konto, keine Telemetrie.
- **Einstellungen** liegen in `%APPDATA%\Gimbo Updater`. Die Deinstallation entfernt Aufgabe und Autostart, die Einstellungen bleiben stehen.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Updater"></p>

## Lizenz und Rechtliches

- **Lizenz:** [GPL-3.0](LICENSE), ohne Gewähr. Wer Gimbo Updater verändert weitergibt, muss den Quellcode unter derselben Lizenz offenlegen.
- **Fremdkomponenten:** Die EXE enthält die .NET-Laufzeit von Microsoft (MIT), [WPF-UI](https://github.com/lepoco/wpfui) mit den Fluent-Symbolen (MIT) und das CommunityToolkit.Mvvm (MIT), siehe [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md) oder **Einstellungen → Über → Lizenzen**. Das Setup ist mit [Inno Setup](https://jrsoftware.org/isinfo.php) gebaut; deren Bedingungen gelten zusätzlich.
- **Marken:** Microsoft und Windows sind Marken von Microsoft, GitHub ist eine Marke von GitHub. Gimbo Updater steht mit keinem von beiden in Verbindung.

## Bauen

```powershell
dotnet publish app/src/GimboUpdater.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Benötigt das .NET 10 SDK. Der Befehl erzeugt die portable EXE. Tests: `dotnet test app/GimboUpdater.sln`. Das Setup entsteht mit Inno Setup aus einem zweiten Publish mit den DLLs neben der EXE; die Schritte dafür stehen im [Workflow](.github/workflows/build.yml), der auch die Releases baut.

---

<div align="center"><sub>Entwickelt von <a href="https://github.com/Hiarni">Hiarni</a> · <a href="LICENSE">GPL-3.0</a></sub></div>
