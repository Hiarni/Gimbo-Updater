<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="72" alt="Gimbo Updater">

# Changes

**Everything new in Gimbo Updater, latest version first.**

[README](README.en.md)

</div>

## 1.3.0

- All-new interface: dark, tidy and in the same style as the newer Gimbo apps
- New “Overview” page: a ring shows how many apps are up to date, with every update and the total size, what is installed and the latest installations below
- “Apps” page with a filter: all, installed, updates, more for Windows and other devices
- Sidebar as you like it, wide with labels or narrow with icons only, switched with a button in the sidebar or in the settings
- Card and menu in the notification area redesigned; install or cancel updates and switch to “Automatic” right there
- New notifications: install updates straight from the notification, plus one when an update is done or has failed
- Progress in the title bar and on the taskbar icon, running downloads can be cancelled in the title bar
- Settings in three tabs, with the full changelog to expand and the licenses of the components used

## 1.2.2

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-en-1.svg" alt="1 bug fix – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | A found update moves up to “Updates” right away instead of only when the check has finished; the check itself is much faster |

</details>

## 1.2.1

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-en-3.svg" alt="3 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Checking no longer uses up the GitHub limit: unchanged releases cost no request, even after several restarts |
| <picture><img src="https://img.shields.io/badge/Settings-14B8A6?style=flat-square" alt="Settings"></picture> | After switching on “More apps and downloads”, versions and download buttons are ready right away |
| <picture><img src="https://img.shields.io/badge/Downloads-F59E0B?style=flat-square" alt="Downloads"></picture> | A file without a checksum from GitHub is no longer saved unchecked |

</details>

## 1.2.0

- Saves the portable version of any Windows app to “Downloads” with one click
- New second column “More from Hiarni” with apps for Android, Fire TV and Android TV and with add-ons to download

## 1.1.0

- Now also detects and updates Materialmanager, which has signed updates like the Gimbo apps

## 1.0.3

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-en-1.svg" alt="1 bug fix – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Security-EF4444?style=flat-square" alt="Security"></picture> | The portable EXE can no longer be run as the admin task, which would load its DLLs from a writable folder |

</details>

## 1.0.2

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-en-1.svg" alt="1 bug fix – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Portable-14B8A6?style=flat-square" alt="Portable"></picture> | The portable ZIP now contains a single EXE, no DLLs next to it |

</details>

## 1.0.1

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Updater@main/docs/badges/fix-en-3.svg" alt="3 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Security-EF4444?style=flat-square" alt="Security"></picture> | Without the admin task, the verified setup can no longer be swapped while the UAC prompt is open |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | A hanging setup with a UAC prompt no longer stops updates, after 15 minutes it counts as an error |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Without a connection or at the GitHub limit the updater no longer rewrites its files every minute and waits for the limit to reset |

</details>

## 1.0.0

- Finds every installed Gimbo app for Windows and shows new versions with “What's new”
- Installs on click, all at once or automatically, only with a valid Gimbo signature
- Running apps are only updated once they are closed, **Now** closes them and starts them again afterwards
- Apps under “Program Files” update without a UAC prompt through a protected task set up by the setup, which installs only signed Gimbo setups
- Per app: automatic, notify only or ignore, skip a version
- Shows more Gimbo apps to install
- In the notification area: card with updates and history, own menu and a notification for new versions
- Keeps itself up to date, also only with a valid signature
