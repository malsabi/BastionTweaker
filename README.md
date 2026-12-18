# Bastion

Bastion is a Windows 11 system tweaker built with WinUI 3 and the Windows App SDK. It reads the state of a machine, explains it and applies reversible tweaks that are described as data, not code.

> Status: **0.1.0.** The app has four pages, designed in Figma first: Home (drives, running processes, last clean), Clean (background scan, review groups, one-step clean), Startup (turn startup entries off and on) and Settings (exclusions, build folders, theme). The agent scans and cleans storage and manages startup entries from the command line. There are no catalog tweaks yet.

## Requirements

| | |
|---|---|
| Operating system | Windows 11 (build 22000 or later), x64 or ARM64 |
| SDK | .NET 10 SDK (pinned in `global.json`) |
| IDE (optional) | Visual Studio 2026 with the WinUI application development workload |

## Projects

| Project | Target | Purpose |
|---|---|---|
| `src/Bastion.App` | WinUI 3, Windows App SDK 2.x | Desktop app. MVVM with CommunityToolkit.Mvvm, dependency injection, English strings in `.resw` resources. |
| `src/Bastion.Core` | `net10.0` | Domain model and interfaces. No Windows dependencies. |
| `src/Bastion.Windows` | `net10.0-windows` | Windows interop, generated with CsWin32 from `NativeMethods.txt`. |
| `src/Bastion.Agent` | `net10.0-windows` console | Headless host. Starts with the caller's rights; a command that needs administrator rights relaunches it elevated. Commands: `scan storage`, `clean storage`, `journal list`, `exclude`, `startup`. |
| `src/Bastion.Catalog` | `net10.0` | Tweak and item definitions as JSON, validated by a JSON schema. |
| `tests/Bastion.Tests` | xUnit v3 | Workflow-level tests. |

## Build and test

```powershell
dotnet restore Bastion.sln
dotnet build Bastion.sln -c Debug -p:Platform=x64
dotnet test Bastion.sln -c Debug -p:Platform=x64
```

Use `-p:Platform=ARM64` to build for ARM64. ARM64 tests need an ARM64 machine.

The app is unpackaged and carries the Windows App SDK runtime with it, so the output folder runs without installing anything:

```powershell
dotnet run --project src/Bastion.App -p:Platform=x64
```

Changing a startup entry that needs administrator rights runs `Bastion.Agent.exe` from the app's folder, elevated for that one command. `dotnet run` does not put the agent there; publish both into one folder, as the release workflow does:

```powershell
dotnet publish src/Bastion.App/Bastion.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/Bastion-0.1.0-win-x64
dotnet publish src/Bastion.Agent/Bastion.Agent.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/Bastion-0.1.0-win-x64
```

## App

The screens and components are designed in Figma (Windows UI kit, Segoe UI Variable, Segoe Fluent Icons) and built with standard WinUI 3 controls and CommunityToolkit settings controls, a Mica backdrop and theme resources, so the app follows the system theme and accent colour. `design/code-connect` maps each Figma component to its XAML control.

- **Home** shows each fixed drive, the running process count and the last clean, refreshed every few seconds and right after a clean.
- **Clean** scans in the background with progress and Cancel. Results are grouped into safe categories and review groups; review items only offer "Open folder". "Clean now" asks for confirmation, then plans and applies in one step under the rules in [Storage clean](#storage-clean), and shows the space freed and what was skipped.
- **Startup** lists Run keys (yours and the machine's, 64- and 32-bit), both Startup folders and the scheduled tasks that start at sign-in. See [Startup](#startup).
- **Settings** holds exclusions, build folders, the theme (system, light or dark) and About.

Work that needs only the user's rights runs in the app's process. Only changes that need administrator rights go to the elevated agent.

## Storage scan

`scan storage` runs one detector per category and prints the findings as JSON on standard output, with progress on standard error. It only reads: nothing is deleted, moved or changed.

```powershell
Bastion.Agent.exe scan storage [--build-root <folder>]... [--exclude <path>]...
```

| Category | What is reported |
|---|---|
| `nuGetCache` | NuGet folders at the locations `dotnet nuget locals all --list` reports |
| `buildOutput` | `bin` and `obj` folders beside a project file, under the build roots (default: each profile's `source` folder); see [Build output](#build-output) for when one is safe |
| `androidEmulator` | Emulator devices and system images, with last-used dates |
| `developerKit` | .NET SDKs, .NET pack versions and Windows SDK versions older than the newest installed |
| `temporaryFiles` | The temporary folder of every user profile and of Windows |
| `componentStore` | What component cleanup could reclaim from WinSxS, as DISM reports it |
| `systemFile` | Page file and hibernation file, with usage and settings |
| `virtualMachine` | Hyper-V and VMware disks and checkpoints |
| `gameInstall` | Games of 4 GiB or more on the system drive |
| `protectedFolder` | `Windows\Installer`, `ProgramData\Package Cache` and `WinSxS`, which are never cleaned |

Each finding has a path, size on disk (allocated) and logical size, a safety level (`safe`, `review`, `protected`), an explanation key with English text in the app resources, and the action a later milestone may offer (`delete`, `move`, `compact`, `settingsChange`, `none`). Any finding that is, lies inside or contains a protected folder is forced to `protected` with no action. The folder walk never follows junctions or symbolic links and records folders it cannot read.

### Build output

A `bin` or `obj` folder is `safe` only when there is evidence that a build made it and that nothing in it belongs to the source tree:

- **Restore evidence.** The `obj` folder holds `project.assets.json` or a `*.nuget.g.props` file at its top level or in a folder directly inside it (`obj\<name>\`), never deeper, and neither `obj` nor that folder may be a link. A `bin` folder qualifies only when such an `obj` folder sits beside it. Without this evidence the folder is `review` (`Storage_Build_OutputUnverified`).
- **Not tracked by git.** Bastion asks git whether it tracks any file inside the folder; it never reads a repository's index itself. If git tracks a file there, the folder is `review` (`Storage_Build_OutputTracked`) and the finding names one tracked file. If git fails, the folder is `review` (`Storage_Build_OutputUnchecked`). If git is not installed or the folder is in no repository, restore evidence alone decides.

A repository's own configuration can make git start other programs, so git is run with care. Its full path is found once, at start-up, on `PATH` only; relative `PATH` entries are ignored. Git runs with the Windows system folder as its working folder and the scanned folder passed with `-C`, never from inside a scanned folder. It runs with `-c core.fsmonitor=false -c core.hooksPath=`, English messages, no prompts and no optional locks. Its listing is read only up to the first tracked file. When Bastion runs elevated, git is not run at all: every build folder that passed the evidence check becomes `review` with `Storage_Build_OutputUnchecked`.

`review` folders are reported but never planned or deleted. At deletion time the restore evidence is checked again; git is not asked again.

### Exclusions

An excluded path never appears in a scan's findings or in a plan, and the deleter refuses it as well. Paths are compared without regard to case, on whole path segments, after removing trailing separators: excluding `...\artifacts` covers `...\artifacts\bin` but not `...\artifacts2`.

```powershell
Bastion.Agent.exe scan storage --exclude <path> [--exclude <path>]...
Bastion.Agent.exe clean storage --exclude <path>...
Bastion.Agent.exe exclude add <path>        # kept in %LOCALAPPDATA%\Bastion\settings\exclusions.json
Bastion.Agent.exe exclude remove <path>     # exit code 1 when the path is not listed
Bastion.Agent.exe exclude list
```

A run excludes the union of its `--exclude` paths, the kept list, and the repository that contains the running agent, which is excluded automatically: git is asked for the top of its working tree with the same care as above, and when git cannot answer, the nearest folder above the agent with a `.git` entry is used. The scan drops findings that are or lie inside an excluded path. The plan also drops items that contain one, and records the exclusions it used. `clean storage --apply` excludes the plan's exclusions plus its own `--exclude` paths, the kept list and the automatic one, and the deleter checks each item both by the path the plan lists and by its final path, so a junction cannot lead into an excluded folder.

The agent starts with the caller's rights (`asInvoker`). A command that declares it needs administrator rights relaunches the agent elevated, in its own window, and returns that run's exit code; other commands run as is. `scan storage` does not need elevation: run from a normal prompt, it reports the component store and other accounts' folders as issues; run from an elevated prompt, it includes them.

## Storage clean

Cleaning touches only three kinds of safe finding: `bin` and `obj` folders beside a project file under the build roots, entries of the NuGet HTTP cache, and entries of the temporary folder of the account running Bastion. Anything marked `review` or `protected`, other accounts' temporary folders and `Windows\Temp` are never touched.

```powershell
Bastion.Agent.exe clean storage [--plan] [--build-root <folder>]... [--exclude <path>]...   # the default: plan only
Bastion.Agent.exe clean storage --apply [<plan id>] [--exclude <path>]...                   # apply the latest or named plan
Bastion.Agent.exe journal list                                        # past runs, newest first
```

`clean storage --plan` lists exactly what would be deleted, with sizes and the total, prints it as JSON and saves it under `%LOCALAPPDATA%\Bastion\plans`. It deletes nothing. Temporary entries are planned only for files neither created nor written in the last 24 hours.

`clean storage --apply` deletes what the plan lists, under rules checked again at deletion time:

- A plan older than 10 minutes is refused (exit code 4) and nothing is deleted.
- Each item must sit directly in a root a clean may touch, worked out again on this machine, and that root must still resolve where it did when the plan was made. An edited plan cannot reach further than a fresh one.
- Every file, folder and link is opened by handle without following reparse points. Its final path must lie inside the allowed root, and it is deleted through that same handle.
- Junctions and symbolic links are removed as links; they are never entered and their targets are never touched.
- A `bin` or `obj` folder is deleted only while a project file still sits beside it and its restore evidence is still there.
- Excluded paths are skipped, whether the plan lists them or a link leads into them.
- Temporary files and links created or written in the last 24 hours stay.
- Nothing inside `Windows\Installer`, `ProgramData\Package Cache` or the component store is deleted, whatever the plan says.
- Files in use, access denied or already gone are skipped, recorded with the reason, and the rest continues.

Every run, planned, applied or refused, writes one record to `%LOCALAPPDATA%\Bastion\journal`: its time, the plan, what was deleted, what was skipped and why, and the bytes freed. `journal list` prints a summary of each.

## Startup

Turning an entry off never deletes it:

- Run keys and Startup folder items are turned off and on the way Task Manager does it, through the `StartupApproved` values under `Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved` (in `HKCU` for your entries, `HKLM` for everyone's).
- Scheduled tasks are disabled and enabled. Tasks under `\Microsoft\Windows` are not listed.
- Entries for all users, and tasks that run elevated or as another account, need administrator rights. They show a shield, and the change runs through the agent with a UAC prompt. Declining the prompt leaves the entry as it was.

Every change is written to `%LOCALAPPDATA%\Bastion\journal\startup` and can be reversed: turn the toggle back, or undo a recorded change with the agent.

```powershell
Bastion.Agent.exe startup list                  # every entry, as JSON
Bastion.Agent.exe startup changes               # the journal, oldest first
Bastion.Agent.exe startup set <id> on|off       # change one entry
Bastion.Agent.exe startup undo <change id>      # reverse a recorded change
```

## Conventions

- C# follows the Malsabi coding style: explicit types (no `var`), file-scoped namespaces, one public type per file, members grouped in ordered `#region` blocks. `.editorconfig` enforces what the compiler can check, and warnings fail the build.
- Package versions live in `Directory.Packages.props`; the product version lives in `Directory.Build.props`.
- Catalog JSON must validate against `src/Bastion.Catalog/Schema/catalog.schema.json`; the tests enforce it.

## Releases

Pushing a tag named `vX.Y.Z` runs the GitHub Actions workflow, which builds, tests and publishes x64 and ARM64 zips to a GitHub release. Keep `Version` in `Directory.Build.props` in step with the tag.

## Licence

[MIT](LICENSE)
