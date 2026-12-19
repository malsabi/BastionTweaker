# Security

Bastion Tweaker cleans up storage, manages startup apps, services and installed apps,
applies Windows tweaks and unlocks files that are in use on Windows 11. To do that it needs administrator rights. This page lists what it changes,
what it never touches, and how to check that the copy you downloaded is the real one.

## What Bastion changes

Bastion changes nothing until you press a button, and every change is written to a
journal under `%ProgramData%\Bastion Tweaker` first. You can see each change on the History page
and undo the ones that can be undone.

| Area | What Bastion does | Can it be undone? |
| --- | --- | --- |
| Clean | Deletes files under **Safe to clean**: build output (`bin` and `obj` folders with build evidence, never ones git tracks), package caches, and temporary files older than 24 hours (yours, `Windows\Temp` and other accounts' Temp folders). Anything marked **Review** or protected is never deleted. | No. Deleted files do not go to the Recycle Bin. |
| Component store | Only when you tick it: runs `DISM /Online /Cleanup-Image /StartComponentCleanup`. Bastion never uses `/ResetBase`, so installed updates can still be uninstalled. | No. |
| Startup apps | Turns entries off and on the way Task Manager does: through the `StartupApproved` registry values and by disabling or enabling scheduled tasks. Nothing is deleted. | Yes. |
| Services | Changes the start type of, starts or stops third-party services. Windows' own services are read-only. Bastion refuses to set a service to Off while a running service depends on it. | Yes: start type and running state. |
| Apps | Starts the app's own uninstaller, or removes a Microsoft Store app for your account only. Bastion never deletes an app's files itself. | No. Reinstall the app. |
| Tweaks | Writes the registry values or power settings the built-in tweak catalog names, after recording the previous value. Settings for you go to the signed-in user's registry hive, found from the Windows shell, not to the administrator account that approved the prompt. | Yes. Undo writes the recorded value back after checking its type and range. |
| Locked files | Asks an app to close, ends a process after a warning, or stops a service through the service manager. Moves the file or folder to your Recycle Bin with your own rights (not administrator rights), or deletes it permanently with the cleaner's deleter and its rules. "Delete at next restart" is a request Bastion keeps in its own data folder; the installed sign-in task deletes the item with the same rules. | No. |
| Install | Copies Bastion to `Program Files\Bastion Tweaker` with an access list that lets only administrators and SYSTEM change it, checks every copied file against the SHA-256 list built into the app, then adds a Start menu shortcut, an Installed apps entry and, when you turn them on, the scheduled scans. | Yes: uninstall from Installed apps, which also removes the scheduled scans. |

### Bastion's own data

Bastion keeps its settings, exclusions, scan plans, tweak records, journals and pending
deletions under `%ProgramData%\Bastion Tweaker`. Bastion runs with administrator rights
and acts on what it reads back, so that folder is created with an access list that lets
only administrators and SYSTEM change it. Bastion checks the folder's owner and access
list every time it starts, and refuses to use it if another account can change it. Data
from earlier versions, under `%LocalAppData%\Bastion`, is moved there once.

A stored record holds only an identifier and a previous value. The registry path,
service name or task path always comes from the catalog built into Bastion or from a
fresh read of the machine, never from the record. The catalogs are embedded in the app,
not loaded from files next to it.

### Locked files refusals

Locked files refuses, with the reason, for anything inside the Windows folder or Program Files,
the protected folders the cleaner never touches, the root of a drive, Bastion's own
folders, programs Windows needs to keep running, the antivirus and Bastion itself. The
check runs on the final path after following links, so a link that leads into one of
those places is refused too. The process checks run again at the moment you act, and
Bastion acts through the handle it opened when it listed the process, after checking that
its image path and start time still match.

### Automatic scans

The scheduled tasks run the agent from `Program Files\Bastion Tweaker` with highest
privileges and a fixed command line (`auto-scan sign-in` or `auto-scan weekly`). Bastion
refuses to create them unless it is running from that folder, because a task pointing at a
folder a normal program could change would let any program gain administrator rights. A
scan never measures or cleans the component store, and deletes nothing unless **Clean
safe items automatically** is on, in which case it uses the same plan and rules as
**Clean now**.

## What Bastion never does

- Change Windows security settings, Microsoft Defender settings or any antivirus
  setting, or add antivirus exclusions.
- Change Windows' own services, or delete anything marked Review or protected.
- Offer a tweak that turns off Windows Security, Windows Update, memory integrity, User
  Account Control or the firewall.
- Use the Windows pending-rename mechanism to delete files at restart.
- Connect to the internet. There is no network code: no update check, no telemetry, no
  crash reporting. You can confirm this by searching the source for `HttpClient`,
  `WebRequest` or `Socket`.

## Administrator rights

Bastion asks for administrator rights once, when it starts. Some programs it runs must
not run elevated, because a folder they read could make them start other programs. Git,
which Bastion asks whether build output is tracked, is the main one. Bastion starts these
with your own, non-elevated rights, taken from the Windows shell. If that is not
possible, git does not run, and the build output is marked **Review** instead of being
cleaned. File Explorer is opened the same way.

The command-line agent (`Bastion.Agent.exe`) does not need administrator rights to scan.
It asks for them only for a change that needs them.

## Check your download

Each release has a `SHA256SUMS.txt` file next to the zips. Compare it with the file you
downloaded:

```powershell
Get-FileHash .\BastionTweaker-0.2.0-win-x64.zip -Algorithm SHA256
```

The hash printed must match the line for that file in `SHA256SUMS.txt`. If it does not,
delete the download and get it again from the project's Releases page.

Releases are not code-signed yet, so Windows SmartScreen may warn you the first time you
run Bastion. Choose **More info**, check that the publisher and file are what you
expect, then **Run anyway**.

## Antivirus false positives

Bastion starts processes with another token, controls services and deletes files. A
heuristic scanner can mistake that combination for malware. If your antivirus flags
Bastion:

1. Check the download's SHA-256 hash as shown above.
2. Report the file to your antivirus vendor as a false positive, for example through
   [Kaspersky OpenTIP](https://opentip.kaspersky.com/) or the
   [Microsoft Security Intelligence submission portal](https://www.microsoft.com/wdsi/filesubmission).
3. Open an issue on this repository with the product name, the detection name and the
   file it flagged.

Please do not turn off your antivirus or add exclusions for Bastion. Bastion never asks
you to.

During development, Kaspersky flagged the test assembly (not the app) as
`HEUR:Trojan.MSIL.Agent.gen`. The trigger was a test startup entry named after a virtual
machine product, compiled next to startup registry paths. The test data now lives in
JSON files read at run time, and the entry has a neutral name.

## Reporting a vulnerability

Please report security problems privately, through **Report a vulnerability** on the
repository's Security tab, not in a public issue. Include the version, the steps to
reproduce, and what you expected to happen.
