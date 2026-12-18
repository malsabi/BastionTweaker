# Developing Bastion Tweaker

This page is for people who build, test or change Bastion Tweaker. For what the app does
and how to use it, see the [README](../README.md); for what it changes on a machine, see
[SECURITY.md](SECURITY.md).

## Requirements

| | |
|---|---|
| Operating system | Windows 11 (build 22000 or later), x64 or ARM64 |
| SDK | .NET 10 SDK (pinned in `global.json`) |
| IDE (optional) | Visual Studio 2026 with the WinUI application development workload |
| Tools | git, used by the tests and by the build output check |

## Projects

| Project | Target | Purpose |
|---|---|---|
| `src/Bastion.App` | WinUI 3, Windows App SDK 2.x | Desktop app (`Bastion.exe`). Views, controls and dependency injection. |
| `src/Bastion.Presentation` | `net10.0` | View models (CommunityToolkit.Mvvm) and the formatting of every text the app shows. No WinUI dependency, so the tests drive the pages through it. |
| `src/Bastion.Core` | `net10.0` | Domain model, interfaces and the managers for startup entries, services, apps and History. No Windows dependencies. |
| `src/Bastion.Windows` | `net10.0-windows` | Windows implementations: registry, services, scheduled tasks, packages, cleaning, signatures. Interop is generated with CsWin32 from `NativeMethods.txt`. |
| `src/Bastion.Agent` | `net10.0-windows` console | Command-line agent (`Bastion.Agent.exe`). Starts with the caller's rights; a command that needs administrator rights relaunches it elevated. |
| `src/Bastion.Catalog` | `net10.0` | Recommendations for known services and apps, and the tweak and item definitions, as JSON validated by `Schema/catalog.schema.json`. |
| `tools/Bastion.Release` | `net10.0` console | Works out the next version and writes the release notes and changelog. |
| `tests/Bastion.Tests` | xUnit v3 | Workflow-level tests against fakes, fixtures and temporary folders. |

## Build, test and run

```powershell
dotnet restore Bastion.sln
dotnet build Bastion.sln -c Debug -p:Platform=x64
dotnet test Bastion.sln -c Debug -p:Platform=x64
dotnet run --project src/Bastion.App -p:Platform=x64
```

Use `-p:Platform=ARM64` to build for ARM64; ARM64 tests need an ARM64 machine. Warnings
fail the build.

The app is unpackaged and carries the Windows App SDK runtime with it, so its output
folder runs without installing anything. It asks for administrator rights when it starts
(`requireAdministrator` in `app.manifest`).

No test changes the machine it runs on. Registry, services, scheduled tasks, apps and the
component store cleaner are replaced by fakes, and files are created in temporary
folders that are deleted afterwards.

## Publish

`dotnet run` does not put the agent next to the app. To get the folder a release ships,
publish both into one folder:

```powershell
dotnet publish src/Bastion.App/Bastion.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/BastionTweaker-win-x64
dotnet publish src/Bastion.Agent/Bastion.Agent.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/BastionTweaker-win-x64
```

For ARM64, use `-p:Platform=ARM64 -r win-arm64`. `artifacts/` is ignored by git.

## Design

Every page and component is designed in Figma first, with the Windows UI kit, Segoe UI
Variable and Segoe Fluent Icons. The app uses standard WinUI 3 controls, a Mica backdrop
and theme resources, so it follows the system theme and accent colour.
`design/code-connect` maps each Figma component to its XAML control, and each XAML file
names the Figma frame it implements in a comment at the top.

The app icon is `src/Bastion.App/Assets/Bastion.ico`, built from the design's renders
of the App icon at 16, 24, 32, 48, 64 and 256 pixels.

## Command-line agent

```text
Bastion.Agent.exe scan storage [--build-root <folder>]... [--exclude <path>]...
Bastion.Agent.exe clean storage [--plan] [--build-root <folder>]... [--exclude <path>]...
Bastion.Agent.exe clean storage --apply [<plan id>] [--exclude <path>]...
Bastion.Agent.exe journal list
Bastion.Agent.exe exclude add|remove <path>
Bastion.Agent.exe exclude list
Bastion.Agent.exe startup list
Bastion.Agent.exe startup changes
Bastion.Agent.exe startup set <id> on|off
Bastion.Agent.exe startup undo <change id>
```

The agent starts with the caller's rights (`asInvoker`). A command that needs
administrator rights relaunches the agent elevated, in its own window, and returns that
run's exit code. The app does its work in its own process and does not use the agent.

### Storage scan

`scan storage` runs one detector per category and prints the findings as JSON on
standard output, with progress on standard error. It only reads.

| Category | What is reported |
|---|---|
| `nuGetCache` | NuGet folders at the locations `dotnet nuget locals all --list` reports |
| `buildOutput` | `bin` and `obj` folders beside a project file, under the build roots (default: each profile's `source` folder) |
| `temporaryFiles` | Your temporary folder |
| `windowsTemporaryFiles` | `Windows\Temp` |
| `otherUsersTemporaryFiles` | The temporary folders of other accounts on the PC |
| `componentStore` | What component cleanup could reclaim from WinSxS, as DISM reports it |
| `androidEmulator` | Emulator devices and system images, with last-used dates |
| `developerKit` | .NET SDKs, .NET pack versions and Windows SDK versions older than the newest installed |
| `systemFile` | Page file and hibernation file, with usage and settings |
| `virtualMachine` | Hyper-V and VMware disks and checkpoints |
| `gameInstall` | Games of 4 GiB or more on the system drive |
| `protectedFolder` | `Windows\Installer`, `ProgramData\Package Cache` and `WinSxS`, which are never deleted from |

Each finding has a path, its size on disk and logical size, a safety level (`safe`,
`review`, `protected`), an explanation key with English text in the app resources, and
an action (`delete`, `move`, `compact`, `settingsChange`, `none`). Any finding that is,
lies inside or contains a protected folder is forced to `protected`. The folder walk
never follows junctions or symbolic links. Run unelevated, the scan reports the
component store and other accounts' folders as unreadable.

The component store is analysed with `DISM /Online /Cleanup-Image /AnalyzeComponentStore`,
which takes about ten minutes when elevated. `scan storage` runs it; the app's scan
never does. On the Clean page it runs only when you press **Measure**, and the last
measurement is kept, with its date, under `%LOCALAPPDATA%\Bastion\component-store`.

### Build output

A `bin` or `obj` folder is `safe` only when a build evidently made it and nothing in it
belongs to the source tree:

- **Restore evidence.** The `obj` folder holds `project.assets.json` or a
  `*.nuget.g.props` file at its top level or one folder down (`obj\<name>\`), never
  deeper, and neither folder is a link. A `bin` folder qualifies only when such an `obj`
  folder sits beside it. Otherwise the folder is `review`.
- **Not tracked by git.** Bastion asks git whether it tracks any file inside the folder.
  If it does, or git fails, the folder is `review`. If git does not answer within 10
  seconds it is stopped and the folder is `review` with its own reason. If git is not
  installed or the folder is in no repository, restore evidence alone decides.

Git runs once for each repository, not for each folder. The repository is found by
looking up from each folder for a `.git` entry, which only reads the file system, so
folders outside every repository never start git. From the top of each repository one
`git ls-files -z --cached -- ":(glob,icase)**/bin/**" ":(glob,icase)**/obj/**"` lists
the tracked files under any `bin` or `obj` folder, and each folder's answer is read from
that list. Up to four repositories are asked at a time.

A repository's configuration can make git start other programs, so git runs with care:
its full path is found once on `PATH` (relative entries ignored); it runs from the
Windows system folder with the repository passed with `-C`, with
`-c core.fsmonitor=false -c core.hooksPath=`, English messages, no prompts and no
optional locks. When Bastion runs elevated, git runs with the user's own unelevated
rights from the shell. If that is not possible, git does not run and the folder becomes
`review`.

### Exclusions

An excluded path never appears in findings or plans, and the deleter refuses it too.
Paths are compared case-insensitively on whole segments: excluding `...\artifacts`
covers `...\artifacts\bin` but not `...\artifacts2`. A run excludes its `--exclude`
paths, the kept list (`%LOCALAPPDATA%\Bastion\settings\exclusions.json`, edited with
`exclude add|remove` or on the Settings page) and the repository that contains the
running agent.

### Storage clean

A clean deletes only safe findings in these categories: build output, the NuGet HTTP
cache, and temporary files (yours, `Windows\Temp` and other accounts' Temp folders).
Component store cleanup (`DISM /Online /Cleanup-Image /StartComponentCleanup`, never
`/ResetBase`) runs only when ticked on the Clean page, last, after the deletions. A plan
made with `clean storage --plan` never includes it.

`clean storage --plan` lists exactly what would be deleted, with sizes, prints it as
JSON and saves it under `%LOCALAPPDATA%\Bastion\plans`. `clean storage --apply` deletes
what the plan lists, under rules checked again at deletion time:

- A plan older than 10 minutes is refused (exit code 4).
- Each item must sit directly in a root a clean may touch, worked out again on this
  machine, so an edited plan cannot reach further than a fresh one.
- Every file, folder and link is opened by handle without following reparse points; its
  final path must lie inside the allowed root, and it is deleted through that handle.
  Links are removed as links and never entered.
- A `bin` or `obj` folder is deleted only while a project file still sits beside it and
  its restore evidence is still there.
- Temporary files created or written in the last 24 hours stay.
- Excluded paths and anything inside `Windows\Installer`, `ProgramData\Package Cache`
  or the component store are skipped, whatever the plan says.
- Files in use, access denied or already gone are skipped with the reason, and the rest
  continues.

Every run writes one record to `%LOCALAPPDATA%\Bastion\journal`; `journal list` prints
them, newest first.

### Startup

Turning an entry off never deletes it. Run keys and Startup folder items are turned off
and on through the `StartupApproved` values, as Task Manager does; scheduled tasks are
disabled and enabled. Tasks under `\Microsoft\Windows` are not listed. A task whose trigger is
not sign-in is listed under Background tasks with its schedule. Every change is written
to `%LOCALAPPDATA%\Bastion\journal\startup` and can be undone.

## Recommendations

`src/Bastion.Catalog/Definitions/services.json` and `apps.json` hold the
recommendations: Keep, Safe to turn off, Start when needed or Suggested to remove, each
with a reason. An entry matches by service name (wildcards allowed), app name or
publisher. A service is a Windows service when its executable is under the Windows
folder and its publisher starts with "Microsoft"; those are read-only. An app is
Suggested to remove only when the catalog suggests it and either its hardware is absent
or it has not been used for 90 days. Last use comes from Prefetch, which needs
administrator rights.

## Releases

Releases are made by the **Release** workflow (`.github/workflows/release.yml`), run by
hand on `main`. It has `contents: write` as its only permission.

1. Runs the full test suite.
2. `tools/Bastion.Release prepare` works out the version from the conventional commits
   since the last `vX.Y.Z` tag (or since the start, with the version in
   `Directory.Build.props` as the base): `feat` raises the minor number, `fix` and
   `perf` the patch number, and `!` or a `BREAKING CHANGE:` footer the major number.
   Other types (`docs`, `test`, `ci`, `chore`) release nothing on their own. It writes
   the version to `Directory.Build.props`, adds the release to `CHANGELOG.md` and writes
   the notes under New, Improved and Fixed.
3. Publishes the app and agent for x64 and ARM64. A commented signing step sits here.
4. Zips each folder as `BastionTweaker-<version>-win-<arch>.zip` and writes
   `SHA256SUMS.txt`.
5. Commits the version and changelog as `chore(release): vX.Y.Z`, tags `vX.Y.Z` and
   pushes both.
6. Creates the GitHub release with the zips, the checksums and the notes.

To see what the next release would be without changing anything:

```powershell
dotnet run --project tools/Bastion.Release -p:Platform=x64 -- next
```

CI (`.github/workflows/ci.yml`) builds x64 and ARM64 and runs the tests on every push.

## Conventions

- Commits follow Conventional Commits with a scope, such as `feat(services): ...` or
  `fix(app): ...`, because the release version and notes are built from them.
- C# follows the Malsabi coding style: explicit types (no `var`), file-scoped
  namespaces, one public type per file, enums in `Enums` folders, members grouped in
  ordered `#region` blocks, no expression-bodied members. `.editorconfig` enforces what
  the compiler can check.
- Every text the app shows lives in `src/Bastion.App/Strings/en-US/Resources.resw`.
  View models use the keys in `StringKeys`; a test checks that each key has text. A text
  with a count has a `_One` twin for the singular.
- Package versions live in `Directory.Packages.props`; the product version lives in
  `Directory.Build.props` and is changed only by the Release workflow.
- Catalog JSON must validate against `src/Bastion.Catalog/Schema/catalog.schema.json`;
  the tests enforce it.
