<p align="center">
  <img src="docs/images/logo.png" alt="Bastion Tweaker logo" width="96" height="96">
</p>

<h1 align="center">Bastion Tweaker</h1>

<p align="center">
  A Windows 11 app that frees disk space, turns off the startup apps, services and installed apps you don't need, applies well-understood Windows tweaks and unlocks files that are in use. It records every change and lets you undo most of them.
</p>

<p align="center">
  <a href="https://github.com/malsabi/BastionTweaker/actions/workflows/ci.yml"><img src="https://github.com/malsabi/BastionTweaker/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI"></a>
  <img src="https://img.shields.io/badge/Windows%2011-x64%20%7C%20ARM64-0F6CBD" alt="Windows 11, x64 and ARM64">
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT-green" alt="MIT licence"></a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/home-dark.png">
  <img src="docs/images/home-light.png" alt="The Home page: drives, running processes, the last clean and suggestions">
</picture>

## Features

- **Clean.** Scans your drives in the background and sorts what it finds into **Safe to clean** and **Review**. One button cleans the safe part: build output, package caches and old temporary files. Component store cleanup is a separate item that you tick yourself. Anything marked Review is only shown, with a button to open its folder.
- **Startup.** Lists every app that starts when you sign in (Run keys, both Startup folders and scheduled tasks), plus third-party background tasks in their own group. You turn them off and on the way Task Manager does. Nothing is deleted.
- **Services.** Shows third-party services with a recommendation for each: Keep, Safe to turn off, Start when needed or Your choice. You can change a service's start type, start it or stop it. Windows' own services are listed read-only.
- **Apps.** Lists desktop and Microsoft Store apps with their real icons, size, install date and last use. Each one uninstalls with its own uninstaller. Apps you no longer use are marked **Suggested to remove**.
- **Tweaks.** Well-understood, reversible Windows settings in four groups: Performance, Privacy, Annoyances and File Explorer. Each one has a plain explanation, a risk label (Safe or Your choice) and a toggle, and says when a restart is needed. **Recommended for this PC** applies every Safe tweak after showing you the list. When a Windows update puts a tweak back, a banner offers to apply it again. Bastion never offers anything that turns off Windows Security, Windows Update, memory integrity, User Account Control or the firewall.
- **Unlock.** Choose a file or folder that won't delete and Bastion shows what is holding it: apps, background processes and services, each with its icon and process number. Close the app, end the process (after a warning about unsaved work) or stop the service, then delete. Bastion refuses for Windows folders, Program Files, protected folders, drive roots, the antivirus and programs Windows needs to keep running.
- **Automatic scans.** Once Bastion is installed for all users from Settings, it can scan when you sign in and every week, and tell you what it found in a notification. It deletes nothing unless you turn on **Clean safe items automatically**.
- **History.** Every change from every page, newest first. Startup, service and tweak changes can be undone from here.
- **Home.** Your drives, running processes and the last clean at a glance, plus suggestions that link to the page that makes the change.
- Follows your Windows theme (light or dark) and accent colour, and works in high contrast.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/clean-dark.png">
  <img src="docs/images/clean-light.png" alt="The Clean page after a scan: items that are safe to clean, the component store and items for review">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/startup-dark.png">
  <img src="docs/images/startup-light.png" alt="The Startup page: apps that start at sign-in, grouped by where they start from, with a toggle each">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/services-dark.png">
  <img src="docs/images/services-light.png" alt="The Services page: third-party services with recommendations, start types and Start or Stop">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/tweaks-dark.png">
  <img src="docs/images/tweaks-light.png" alt="The Tweaks page: the reset banner, Recommended for this PC, and tweaks with risk labels and toggles">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/unlock-dark.png">
  <img src="docs/images/unlock-light.png" alt="The Unlock page: the apps and service holding a file, with Close app, End process, Stop service and Delete">
</picture>

The screenshots show sample data: a fictional PC with a user named alex.

## Download

1. Open the [Releases](https://github.com/malsabi/BastionTweaker/releases) page and download the zip for your PC:
   - `BastionTweaker-<version>-win-x64.zip` for most PCs (Intel and AMD).
   - `BastionTweaker-<version>-win-arm64.zip` for ARM PCs, such as those with a Snapdragon processor.
2. Check the download against `SHA256SUMS.txt` from the same release:

   ```powershell
   Get-FileHash .\BastionTweaker-<version>-win-x64.zip -Algorithm SHA256
   ```

3. Extract the zip to a folder of your choice and run `Bastion.exe`. The zip runs as it is, wherever you put it.

Automatic scans need Bastion installed for all users. In **Settings**, select **Install** under Automatic scans. Bastion copies itself to `Program Files\Bastion Tweaker`, where only administrators can change it, checks every copied file against the list built into the app, and adds a Start menu shortcut and an entry in **Installed apps**. Uninstalling from there also removes the scheduled scans.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/settings-dark.png">
  <img src="docs/images/settings-light.png" alt="Settings: exclusions, build folders, and Automatic scans with the Install card">
</picture>

Bastion asks for administrator rights when it starts. Releases are not code-signed yet, so SmartScreen may warn you the first time. If it does, choose **More info**, then **Run anyway**.

## How to use

1. **Home** shows your drives and what Bastion suggests. Each suggestion links to the page that handles it.
2. On **Clean**, select **Scan now**. When the scan finishes, check the **Safe to clean** list, then select **Clean now** and confirm. Bastion shows how much space it freed and what it skipped.
3. **Startup**, **Services** and **Apps** show a badge and a reason for every item. Change what you like:
   - A startup toggle applies at once.
   - Service start types collect in a Changes bar until you select **Apply**. **Start** and **Stop** act at once.
   - **Uninstall** always asks first.

   Bastion asks again before you change something it recommends keeping.
4. On **Tweaks**, turn a tweak on or off with its toggle, or select **Recommended for this PC** to apply all Safe tweaks at once.
5. On **Unlock**, select **Browse file** or **Browse folder**. Close or end what holds it, then select **Delete**. If something can't be released, **Delete at next restart** removes the item the next time you sign in (installed copy only).
6. **History** lists what you changed. Select **Undo** next to a startup, service or tweak change to reverse it.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/apps-dark.png">
  <img src="docs/images/apps-light.png" alt="The Apps page: desktop and Store apps with icons, size, last use and Uninstall">
</picture>

## Requirements

- Windows 11 (version 21H2, build 22000, or later), x64 or ARM64.
- Administrator rights.
- Nothing else: the .NET runtime and the Windows App SDK come inside the zip.

## Safety

- Nothing changes until you press a button, and every change is written to a journal under `%ProgramData%\Bastion Tweaker` first. Only administrators and SYSTEM can change that folder; Bastion checks this every time it starts and refuses to use the folder otherwise.
- Startup, service and tweak changes can be undone. Cleans, uninstalls and Unlock deletions cannot, so Bastion asks before each.
- Before a tweak is applied, the previous value is recorded. Undo writes it back only after checking its type and range, and always to the place the built-in catalog names.
- Bastion never changes Windows' own services and never deletes anything marked Review or protected. It refuses to turn off a service while a running service depends on it.
- Bastion never changes security or antivirus settings and never adds antivirus exclusions.
- Bastion does not connect to the internet: no update check, no telemetry.

[docs/SECURITY.md](docs/SECURITY.md) lists exactly what each page changes, and covers antivirus false positives and how to report a vulnerability.

## Build from source

You need Windows 11 and the .NET 10 SDK (the version is pinned in `global.json`).

```powershell
git clone https://github.com/malsabi/BastionTweaker.git
cd BastionTweaker
dotnet build Bastion.sln -c Debug -p:Platform=x64
dotnet test Bastion.sln -c Debug -p:Platform=x64
```

To see every page without your own data, start the app with sample data:

```powershell
.\Bastion.exe --sample-data
```

It shows a fictional PC, keeps its settings in a temporary folder that is removed when the window closes, and changes nothing on your PC.

[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) covers the project layout, the command-line agent, publishing, the release workflow and the coding conventions.

## Roadmap

- Code-signed releases.
- More services and apps in the recommendation catalog.
- Export of the History.
- Languages other than English.

## Licence

[MIT](LICENSE)
