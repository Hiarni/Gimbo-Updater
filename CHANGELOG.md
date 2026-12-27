<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

<img src="docs/icon.png" width="72" alt="Gimbo Updater">

# Änderungen

**Alle Neuerungen im Gimbo Updater, die neueste Version zuerst.**

[README](README.md)

</div>

## 1.3.0

- Ganz neue Oberfläche: dunkel, aufgeräumt und im selben Stil wie die neueren Gimbo-Apps
- Neue Seite „Übersicht“: ein Ring zeigt, wie viele Apps aktuell sind, darunter alle Updates mit Gesamtgröße, der Bestand und die letzten Installationen
- Seite „Apps“ mit Filter: alle, installiert, Updates, weitere für Windows und andere Geräte
- Seitenleiste nach Wahl breit mit Beschriftung oder schmal nur mit Symbolen, umschaltbar mit einem Knopf in der Leiste oder in den Einstellungen
- Karte und Menü im Infobereich neu gestaltet; Updates lassen sich dort direkt installieren, abbrechen und auf „Automatisch“ stellen
- Neue Meldungen: Updates gleich aus der Meldung installieren, dazu eine Meldung, wenn ein Update fertig oder fehlgeschlagen ist
- Fortschritt in der Titelleiste und am Symbol in der Taskleiste; ein laufender Download lässt sich in der Titelleiste abbrechen
- Einstellungen in drei Reitern, mit dem ganzen Changelog zum Aufklappen und den Lizenzen der verwendeten Bausteine

## 1.2.2

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-de-1.svg" alt="1 Fehlerbehebung – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein gefundenes Update rutscht sofort nach oben zu „Updates“ und nicht erst am Ende der Suche; die Suche selbst ist deutlich schneller |

</details>

## 1.2.1

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-de-3.svg" alt="3 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Die Suche verbraucht das GitHub-Limit nicht mehr: unveränderte Releases kosten keine Abfrage, auch nach mehreren Programmstarts |
| <picture><img src="https://img.shields.io/badge/Einstellungen-14B8A6?style=flat-square" alt="Einstellungen"></picture> | Nach dem Einschalten von „Weitere Apps und Downloads“ stehen Versionen und Download-Knöpfe sofort bereit |
| <picture><img src="https://img.shields.io/badge/Downloads-F59E0B?style=flat-square" alt="Downloads"></picture> | Eine Datei, für die GitHub keine Prüfsumme nennt, wird nicht mehr ungeprüft gespeichert |

</details>

## 1.2.0

- Speichert die portable Version jeder Windows-App mit einem Klick in „Downloads“
- Neue zweite Spalte „Mehr von Hiarni“ mit Apps für Android, Fire TV und Android TV und mit Erweiterungen zum Herunterladen

## 1.1.0

- Erkennt und aktualisiert jetzt auch den Materialmanager, der wie die Gimbo-Apps signierte Updates hat

## 1.0.3

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-de-1.svg" alt="1 Fehlerbehebung – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sicherheit-EF4444?style=flat-square" alt="Sicherheit"></picture> | Die portable EXE lässt sich nicht mehr als Admin-Aufgabe starten, die ihre DLLs aus einem beschreibbaren Ordner lädt |

</details>

## 1.0.2

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-de-1.svg" alt="1 Fehlerbehebung – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Portabel-14B8A6?style=flat-square" alt="Portabel"></picture> | Die portable ZIP enthält nur noch eine einzige EXE, keine DLLs daneben |

</details>

## 1.0.1

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-de-3.svg" alt="3 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sicherheit-EF4444?style=flat-square" alt="Sicherheit"></picture> | Ohne Admin-Aufgabe lässt sich das geprüfte Setup während der UAC-Abfrage nicht mehr austauschen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein hängendes Setup mit UAC-Abfrage hält die Updates nicht mehr an, nach 15 Minuten gilt es als Fehler |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ohne Netz oder im GitHub-Limit schreibt der Updater nicht mehr jede Minute seine Dateien neu und wartet das Limit ab |

</details>

## 1.0.0

- Findet alle installierten Gimbo-Apps für Windows und zeigt neue Versionen mit „Was ist neu“
- Installiert auf Klick, alle auf einmal oder automatisch, nur mit gültiger Gimbo-Signatur
- Laufende Apps werden erst nach dem Schließen aktualisiert, **Jetzt** schließt sie und startet sie danach wieder
- Apps unter „Programme“ ohne UAC-Abfrage über eine geschützte Aufgabe des Setups, die nur signierte Gimbo-Setups installiert
- Je App: automatisch, nur Hinweis oder ignorieren, eine Version überspringen
- Zeigt weitere Gimbo-Apps zum Installieren
- Im Infobereich: Karte mit Updates und Verlauf, eigenes Menü und Meldung bei neuen Versionen
- Hält sich selbst aktuell, ebenfalls nur mit gültiger Signatur
