# Bastion

Bastion is a Windows 11 system tweaker built with WinUI 3 and the Windows App SDK. It reads the state of a machine, explains it and applies reversible tweaks that are described as data, not code.

> Status: **0.1.0, scaffold only.** The app opens an empty navigation shell. There are no tweaks, no agent commands and no visual design yet; the design will come from Figma.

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
| `src/Bastion.Agent` | `net10.0-windows` console | Headless host for work that needs administrator rights. No commands yet. |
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

## Conventions

- C# follows the Malsabi coding style: explicit types (no `var`), file-scoped namespaces, one public type per file, members grouped in ordered `#region` blocks. `.editorconfig` enforces what the compiler can check, and warnings fail the build.
- Package versions live in `Directory.Packages.props`; the product version lives in `Directory.Build.props`.
- Catalog JSON must validate against `src/Bastion.Catalog/Schema/catalog.schema.json`; the tests enforce it.

## Releases

Pushing a tag named `vX.Y.Z` runs the GitHub Actions workflow, which builds, tests and publishes x64 and ARM64 zips to a GitHub release. Keep `Version` in `Directory.Build.props` in step with the tag.

## Licence

[MIT](LICENSE)
