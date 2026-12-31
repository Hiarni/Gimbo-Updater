<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="README.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="112" alt="Gimbo Updater">

# Gimbo Updater

**Keeps every Gimbo app on your PC up to date, quietly from the notification area.**

Finds installed Gimbo apps · checks for updates regularly · installs on click or automatically · Gimbo signature only · shows more Gimbo apps

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Updater?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![License](https://img.shields.io/badge/License-GPL--3.0-f5a623)

[**Download**](../../releases/latest) · [**All versions**](../../releases) · [**Changelog**](CHANGELOG.en.md)

<sub>Windows 10/11 (64-bit) · setup or portable ZIP (a single EXE) · German and English · light, warm and dark</sub>

</div>

> [!TIP]
> **Necessary? No. Handy? Yes.**
>
> Every Gimbo app has its own update function and stays up to date without Gimbo Updater too. Gimbo Updater is the convenience on top:
>
> - **Everything at a glance:** every Gimbo app with its version and update in one list
> - **Update together:** with a click or automatically, even apps that are not running right now
> - **More to download:** portable versions and downloads for Android and Fire TV

![Overview with the ring, three updates and the installed apps](docs/screenshots/en/overview.png)

## Quick start

1. Run the **setup** (recommended) from [Releases](../../releases/latest). It asks for administrator rights once; after that Gimbo Updater runs without them and stays in the notification area.
2. The **Overview** shows how many apps are up to date, with every update below. All apps are under **Apps**.
3. **Update** downloads, verifies and installs silently. If you would rather not click at all, switch to **Automatic** under **Settings → Updates**.

> If SmartScreen warns you: *More info* → *Run anyway*.

**Setup or portable?** The portable ZIP holds a single EXE and needs no installation. It lacks two things in return: it does not update itself, and for apps under [“Program Files”](#apps-under-program-files) Windows asks before every update.

## Features

| Area | What it does |
|---|---|
| **Overview** | A ring with the share of up-to-date apps, every update with the total size, what is installed and the latest installations |
| **Apps** | Everything in one list, filtered by installed, updates, more for Windows and other devices |
| **Checking** | At start, then every hour up to once a day; asks GitHub sparingly: first the release feed, which does not count against the GitHub limit, the API only after a change |
| **Installing** | Automatic, notify only (default) or off; on click one by one or all at once. A running app is only updated once it is closed, **Now** closes it and starts it again afterwards, Gimbo Air, Gimbo Shot and Gimbo Start quietly in the background |
| **Per app** | As set, automatic, notify only or ignore; a version can be skipped |
| **What's new** | Expands at every update, taken from the app's changelog |
| **New apps** | Windows apps you do not have yet, with a description; **Install** opens their setup |
| **Portable** | The ZIP button next to each app saves its portable version, if there is one, to “Downloads”, checked against its checksum |
| **More from Hiarni** | A second column under “Apps” with apps for Android, Fire TV and Android TV and with add-ons, to download to “Downloads”; can be turned off in the settings together with the apps that are not installed |
| **Notification area** | Click shows a card with updates and history, right-click a menu, double-click the window; starts quietly with Windows if you like |
| **Notification** | Briefly bottom right for new versions, once per version, with a button to install; also when an update is done or has failed; can be turned off |
| **Sidebar** | Wide with labels or narrow with icons only, switched in the sidebar or in the settings |
| **Look** | Light, warm or dark theme, or automatically light and dark like Windows. Window size and position are remembered |

<p align="center">
<img src="docs/screenshots/en/flyout.png" width="300" alt="Card at the notification area">
&nbsp;
<img src="docs/screenshots/en/menu.png" width="250" alt="Notification area menu">
&nbsp;
<img src="docs/screenshots/en/toast.png" width="300" alt="Notification about new updates">
</p>

![All apps and the column “More from Hiarni”](docs/screenshots/en/apps.png)

<p align="center">
<img src="docs/screenshots/en/overview-light.png" width="420" alt="Overview in the light theme">
&nbsp;
<img src="docs/screenshots/en/overview-warm.png" width="420" alt="Overview in the warm theme">
</p>

<p align="center">
<img src="docs/screenshots/en/compact.png" width="328" alt="Narrow sidebar with icons only">
&nbsp;
<img src="docs/screenshots/en/settings.png" width="492" alt="Settings">
</p>

## Which apps

| App | What it is for |
|---|---|
| **[Gimbo Backup](https://github.com/Hiarni/Gimbo-Backup)** | Backs up Windows and your folders in one program. |
| **[Gimbo Converter](https://github.com/Hiarni/Gimbo-Converter)** | Shrinks movie and TV libraries without visible quality loss. |
| **[Gimbo Defragger](https://github.com/Hiarni/Gimbo-Defragger)** | Defragments drives, made for HDDs, gentle on SSDs. |
| **[Gimbo Wall](https://github.com/Hiarni/Gimbo-Wall)** | A firewall that asks before an app goes online. |
| **[Gimbo Viewer](https://github.com/Hiarni/Gimbo-Viewer)** | Pictures, videos and music in one lean, very fast window. |
| **[Gimbo Air](https://github.com/Hiarni/Gimbo-Air)** | One folder on PC and phone, only on your own Wi-Fi. |
| **[Gimbo Covery](https://github.com/Hiarni/Gimbo-Covery)** | Brings back deleted files from drives, memory cards and phones. |
| **[Gimbo Audioman](https://github.com/Hiarni/Gimbo-Audioman)** | Tidies up music collections: tags, covers, names and formats. |
| **[Gimbo Shot](https://github.com/Hiarni/Gimbo-Shot)** | Captures your screen as image or video, with editor and text recognition. |
| **[Gimbo Start](https://github.com/Hiarni/Gimbo-Start)** | A start menu of its own for Windows 11, with its own taskbar icon. |
| **[Gimbo Locker](https://github.com/Hiarni/Gimbo-Locker)** | Locks BitLocker drives with one click. |
| **[Gimbo Stats](https://github.com/Hiarni/Gimbo-Stats)** | CPU, GPU, memory, network and temperatures in your taskbar. |
| **[GUI for IPBan](https://github.com/Hiarni/GUI-for-IPBan)** | A front end for IPBan: see what is blocked and set everything up. |
| **[Materialmanager](https://github.com/Hiarni/Materialmanager)** | Filament, models and Bambu Lab printers in one place. |
| **[Steam Art Manager](https://github.com/Hiarni/Steam-Art-Manager)** | Covers, heroes, logos and icons for your Steam library. |
| **[Green Curve](https://github.com/Hiarni/Green-Curve)** | Adjust the voltage and clock curve of NVIDIA graphics cards. |
| **[Gimbo Updater](https://github.com/Hiarni/Gimbo-Updater)** | Keeps every Gimbo app on your PC up to date. |

An app is found through its setup's entry in Windows. Gimbo Updater does not see an app that was only unpacked from a portable ZIP.

### More from Hiarni

| Download | For | What it is |
|---|---|---|
| **[Gimbo Calendar](https://github.com/Hiarni/Gimbo-Calendar)** | Android | Calendar with shift plan, tasks and widgets. |
| **[Gimbo Gallery](https://github.com/Hiarni/Gimbo-Gallery)** | Android | Photos and videos with an editor and sorting out. |
| **[Gimbo Air](https://github.com/Hiarni/Gimbo-Air)** | Android | The counterpart to Gimbo Air on your PC. |
| **[Gimbo Home](https://github.com/Hiarni/Gimbo-Home)** | Android | Lean launcher, no ads, no account. |
| **[Gimbo Weather](https://github.com/Hiarni/Gimbo-Weather)** | Android | Weather with radar, storms and widgets. |
| **[Gimbo Auth](https://github.com/Hiarni/Gimbo-Auth)** | Android | Two-factor codes, encrypted and offline. |
| **[WiFi-Disabler](https://github.com/Hiarni/WiFi-Disabler)** | Android | Turns Wi-Fi off on networks you chose. |
| **[Gimbo Launcher](https://github.com/Hiarni/Gimbo-Launcher)** | Fire TV, Android TV | A calm home screen for Fire TV. |
| **[Ephyro](https://github.com/Hiarni/Ephyro)** | Fire TV, Android TV | Jellyfin on your TV. |
| **[Sonder for Rainmeter](https://github.com/Hiarni/Rainmeter-Sonder)** | Add-on | Desktop theme with weather, radar and warnings. |
| **[FluentBird](https://github.com/Hiarni/FluentBird)** | Add-on | Windows 11 look for Thunderbird. |
| **[GMod Server Sounds](https://github.com/Hiarni/GMod-Server-Sounds)** | Add-on | ULX addon for Garry's Mod. |
| **[FACommands](https://github.com/Hiarni/FACommands)** | Add-on | Plugin for TShock (Terraria). |

These files are only saved, never opened or installed. Anything without a Gimbo signature is marked “not signed” in its tooltip.

## Apps under “Program Files”

Backup, Defragger, Wall, Covery, Locker, GUI for IPBan, Steam Art Manager, Green Curve and Gimbo Updater itself live under “Program Files” and need administrator rights to update.

For them the setup creates the task `\Gimbo Updater\Admin-Updates`. Gimbo Updater itself runs without administrator rights and only hands the task the **names** of the apps. The task fetches release and file from GitHub itself, checks signature and checksum and installs silently. If the task is ever missing, **Settings → Updates → Set up** creates it again.

Without the task (portable ZIP) Windows asks on every such update, so “Automatic” does not install these apps by itself then but only reports them.

If the PC only reaches the internet through a proxy that is set in the user account alone, the task cannot reach GitHub. Copy the proxy to Windows once (command prompt as administrator: `netsh winhttp import proxy source=ie`).

## What you can rely on

- **Signed updates only:** an update is installed only if the Gimbo signature matches the file, the version and the checksum. Otherwise nothing changes.
- **GitHub only:** files come exclusively from the releases of the Gimbo repos (`github.com/Hiarni/...`), over HTTPS. Every downloaded file is checked against the checksum GitHub lists for it.
- **No interruptions:** automatic updates only install while the app is not running.
- **Tightly limited admin rights:** the task accepts no paths, addresses or commands, only app names from the built-in list. It runs as SYSTEM rather than in the user account, so no program in the account can use environment variables to run its own code with administrator rights. Signed-in users may start it, only administrators may change it.
- **Servers:** Gimbo Updater only talks to GitHub: `github.com` and `api.github.com` for checking, `github.com` for downloads, which GitHub delivers from its file servers (`githubusercontent.com`). No account, no telemetry.
- **Settings** live in `%APPDATA%\Gimbo Updater`. Uninstalling removes the task and the autostart entry, the settings stay.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Updater"></p>

## License and legal

- **License:** [GPL-3.0](LICENSE), without warranty. If you distribute a modified Gimbo Updater, you must publish its source code under the same license.
- **Third-party components:** the EXE contains the .NET runtime by Microsoft (MIT), [WPF-UI](https://github.com/lepoco/wpfui) with the Fluent icons (MIT) and CommunityToolkit.Mvvm (MIT), see [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md) or **Settings → About → Licenses**. The setup is built with [Inno Setup](https://jrsoftware.org/isinfo.php); their terms apply as well.
- **Trademarks:** Microsoft and Windows are trademarks of Microsoft, GitHub is a trademark of GitHub. Gimbo Updater is not affiliated with either.

## Building

```powershell
dotnet publish app/src/GimboUpdater.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Needs the .NET 10 SDK. The command creates the portable EXE. Tests: `dotnet test app/GimboUpdater.sln`. The setup is made with Inno Setup from a second publish with the DLLs next to the EXE; the steps are in the [workflow](.github/workflows/build.yml), which also builds the releases.

---

<div align="center"><sub>Made by <a href="https://github.com/Hiarni">Hiarni</a> · <a href="LICENSE">GPL-3.0</a></sub></div>
