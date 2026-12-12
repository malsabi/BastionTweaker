# Bastion

Bastion is a Windows 11 system tweaker built with WinUI 3 and the Windows App SDK. It reads the state of a machine, explains it and applies reversible tweaks that are described as data, not code.

> Status: **0.1.0, milestone 1.** The agent can scan storage and report what uses disk space; it changes nothing. The app opens an empty navigation shell. There are no tweaks and no visual design yet; the design will come from Figma.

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
| `src/Bastion.Agent` | `net10.0-windows` console | Headless host. Starts with the caller's rights; a command that needs administrator rights relaunches it elevated. Commands: `scan storage`. |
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

## Storage scan

`scan storage` runs one detector per category and prints the findings as JSON on standard output, with progress on standard error. It only reads: nothing is deleted, moved or changed.

```powershell
Bastion.Agent.exe scan storage [--build-root <folder>]...
```

| Category | What is reported |
|---|---|
| `nuGetCache` | NuGet folders at the locations `dotnet nuget locals all --list` reports |
| `buildOutput` | `bin` and `obj` folders beside a project file, under the build roots (default: each profile's `source` folder) |
| `androidEmulator` | Emulator devices and system images, with last-used dates |
| `developerKit` | .NET SDKs, .NET pack versions and Windows SDK versions older than the newest installed |
| `temporaryFiles` | The temporary folder of every user profile and of Windows |
| `componentStore` | What component cleanup could reclaim from WinSxS, as DISM reports it |
| `systemFile` | Page file and hibernation file, with usage and settings |
| `virtualMachine` | Hyper-V and VMware disks and checkpoints |
| `gameInstall` | Games of 4 GiB or more on the system drive |
| `protectedFolder` | `Windows\Installer`, `ProgramData\Package Cache` and `WinSxS`, which are never cleaned |

Each finding has a path, size on disk (allocated) and logical size, a safety level (`safe`, `review`, `protected`), an explanation key with English text in the app resources, and the action a later milestone may offer (`delete`, `move`, `compact`, `settingsChange`, `none`). Any finding that is, lies inside or contains a protected folder is forced to `protected` with no action. The folder walk never follows junctions or symbolic links and records folders it cannot read.

The agent starts with the caller's rights (`asInvoker`). A command that declares it needs administrator rights relaunches the agent elevated, in its own window, and returns that run's exit code; other commands run as is. `scan storage` does not need elevation: run from a normal prompt, it reports the component store and other accounts' folders as issues; run from an elevated prompt, it includes them.

## Conventions

- C# follows the Malsabi coding style: explicit types (no `var`), file-scoped namespaces, one public type per file, members grouped in ordered `#region` blocks. `.editorconfig` enforces what the compiler can check, and warnings fail the build.
- Package versions live in `Directory.Packages.props`; the product version lives in `Directory.Build.props`.
- Catalog JSON must validate against `src/Bastion.Catalog/Schema/catalog.schema.json`; the tests enforce it.

## Releases

Pushing a tag named `vX.Y.Z` runs the GitHub Actions workflow, which builds, tests and publishes x64 and ARM64 zips to a GitHub release. Keep `Version` in `Directory.Build.props` in step with the tag.

## Licence

[MIT](LICENSE)
