# Security

Bastion Tweaker cleans up storage and manages startup apps, services and installed apps
on Windows 11. To do that it needs administrator rights. This page lists what it changes,
what it never touches, and how to check that the copy you downloaded is the real one.

## What Bastion changes

Bastion changes nothing until you press a button, and every change is written to a
journal under `%LocalAppData%\Bastion` first. You can see each change on the History page
and undo the ones that can be undone.

| Area | What Bastion does | Can it be undone? |
| --- | --- | --- |
| Clean | Deletes files under **Safe to clean**: build output (`bin` and `obj` folders with build evidence, never ones git tracks), package caches, and temporary files older than 24 hours (yours, `Windows\Temp` and other accounts' Temp folders). Anything marked **Review** or protected is never deleted. | No. Deleted files do not go to the Recycle Bin. |
| Component store | Only when you tick it: runs `DISM /Online /Cleanup-Image /StartComponentCleanup`. Bastion never uses `/ResetBase`, so installed updates can still be uninstalled. | No. |
| Startup apps | Turns entries off and on the way Task Manager does: through the `StartupApproved` registry values and by disabling or enabling scheduled tasks. Nothing is deleted. | Yes. |
| Services | Changes the start type of, starts or stops third-party services. Windows' own services are read-only. Bastion refuses to set a service to Off while a running service depends on it. | Yes: start type and running state. |
| Apps | Starts the app's own uninstaller, or removes a Microsoft Store app for your account only. Bastion never deletes an app's files itself. | No. Reinstall the app. |

Bastion also writes its own settings, scan plans and journals under
`%LocalAppData%\Bastion`.

## What Bastion never does

- Change Windows security settings, Microsoft Defender settings or any antivirus
  setting, or add antivirus exclusions.
- Change Windows' own services, or delete anything marked Review or protected.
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
