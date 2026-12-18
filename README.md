<p align="center">
  <img src="docs/images/logo.png" alt="Bastion Tweaker logo" width="96" height="96">
</p>

<h1 align="center">Bastion Tweaker</h1>

<p align="center">
  A Windows 11 app that frees disk space and turns off the startup apps, services and installed apps you don't need, recording every change and letting you undo most of them.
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
- **History.** Every change from every page, newest first. Startup and service changes can be undone from here.
- **Home.** Your drives, running processes and the last clean at a glance, plus suggestions that link to the page that makes the change.
- Follows your Windows theme (light or dark) and accent colour, and works in high contrast.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/services-dark.png">
  <img src="docs/images/services-light.png" alt="The Services page: third-party services with recommendations, start types and Start or Stop">
</picture>

## Download

1. Open the [Releases](https://github.com/malsabi/BastionTweaker/releases) page and download the zip for your PC:
   - `BastionTweaker-<version>-win-x64.zip` for most PCs (Intel and AMD).
   - `BastionTweaker-<version>-win-arm64.zip` for ARM PCs, such as those with a Snapdragon processor.
2. Check the download against `SHA256SUMS.txt` from the same release:

   ```powershell
   Get-FileHash .\BastionTweaker-<version>-win-x64.zip -Algorithm SHA256
   ```

3. Extract the zip to a folder of your choice and run `Bastion.exe`. There is nothing to install.

Bastion asks for administrator rights when it starts. Releases are not code-signed yet, so SmartScreen may warn you the first time. If it does, choose **More info**, then **Run anyway**.

## How to use

1. **Home** shows your drives and what Bastion suggests. Each suggestion links to the page that handles it.
2. On **Clean**, select **Scan now**. When the scan finishes, check the **Safe to clean** list, then select **Clean now** and confirm. Bastion shows how much space it freed and what it skipped.
3. **Startup**, **Services** and **Apps** show a badge and a reason for every item. Change what you like:
   - A startup toggle applies at once.
   - Service start types collect in a Changes bar until you select **Apply**. **Start** and **Stop** act at once.
   - **Uninstall** always asks first.

   Bastion asks again before you change something it recommends keeping.
4. **History** lists what you changed. Select **Undo** next to a startup or service change to reverse it.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/apps-dark.png">
  <img src="docs/images/apps-light.png" alt="The Apps page: desktop and Store apps with icons, size, last use and Uninstall">
</picture>

## Requirements

- Windows 11 (version 21H2, build 22000, or later), x64 or ARM64.
- Administrator rights.
- Nothing else: the .NET runtime and the Windows App SDK come inside the zip.

## Safety

- Nothing changes until you press a button, and every change is written to a journal under `%LocalAppData%\Bastion` first.
- Startup and service changes can be undone. Cleans and uninstalls cannot, so Bastion asks before either.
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

[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) covers the project layout, the command-line agent, publishing, the release workflow and the coding conventions.

## Roadmap

- Code-signed releases.
- More services and apps in the recommendation catalog.
- Tweaks: Windows settings described as data in the catalog, each with its own undo.
- Export of the History.
- Languages other than English.

## Licence

[MIT](LICENSE)
