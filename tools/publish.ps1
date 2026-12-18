<#
.SYNOPSIS
    Publishes the app and the agent into one portable folder and embeds the build's file
    list in the app, so "Install Bastion Tweaker" can check every copied file.

.DESCRIPTION
    1. Publishes the agent and the app, self-contained, into the output folder, and copies
       the license, readme and changelog next to them.
    2. Writes the SHA-256 of every file there but Bastion.dll and the .pdb files, in the
       "<sha256>  <relative path>" form sha256sum writes.
    3. Publishes the app again with that list embedded, into a folder of its own, and
       copies only the new Bastion.dll over the first one. Nothing else changes, so the
       list still describes every other file.
    4. Checks every listed file against the list, and fails if any differs.

.EXAMPLE
    ./tools/publish.ps1 -Platform x64 -Rid win-x64 -Output artifacts/BastionTweaker-win-x64
#>
param(
    [ValidateSet('x64', 'ARM64')][string]$Platform = 'x64',
    [ValidateSet('win-x64', 'win-arm64')][string]$Rid = 'win-x64',
    [Parameter(Mandatory = $true)][string]$Output,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Invoke-Publish([string]$Project, [string]$Destination, [string[]]$Extra = @()) {
    dotnet publish $Project -c $Configuration "-p:Platform=$Platform" -r $Rid --self-contained true -o $Destination @Extra
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $Project failed." }
}

function Get-RelativeFiles([string]$Folder) {
    $full = (Resolve-Path $Folder).Path.TrimEnd('\')
    Get-ChildItem -LiteralPath $full -Recurse -File | ForEach-Object {
        [pscustomobject]@{ Full = $_.FullName; Relative = $_.FullName.Substring($full.Length + 1) }
    }
}

if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }
Invoke-Publish 'src/Bastion.Agent/Bastion.Agent.csproj' $Output
Invoke-Publish 'src/Bastion.App/Bastion.App.csproj' $Output
# CHANGELOG.md exists only in a release run, which writes it before publishing.
Copy-Item LICENSE, README.md $Output
if (Test-Path CHANGELOG.md) { Copy-Item CHANGELOG.md $Output }

$intermediate = Join-Path $root "obj/publish/$Rid"
New-Item -ItemType Directory -Force $intermediate | Out-Null
$manifest = Join-Path $intermediate 'integrity.txt'
$lines = Get-RelativeFiles $Output |
    Where-Object { $_.Relative -ne 'Bastion.dll' -and $_.Relative -notlike '*.pdb' } |
    Sort-Object Relative |
    ForEach-Object { "$((Get-FileHash -LiteralPath $_.Full -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Relative.Replace('\', '/'))" }
[IO.File]::WriteAllLines($manifest, [string[]]$lines, [Text.UTF8Encoding]::new($false))

$second = Join-Path $intermediate 'app'
if (Test-Path $second) { Remove-Item -Recurse -Force $second }
Invoke-Publish 'src/Bastion.App/Bastion.App.csproj' $second @("-p:BastionIntegrityManifest=$manifest")
Copy-Item -LiteralPath (Join-Path $second 'Bastion.dll') -Destination (Join-Path $Output 'Bastion.dll') -Force
if (Test-Path (Join-Path $second 'Bastion.pdb')) { Copy-Item -LiteralPath (Join-Path $second 'Bastion.pdb') -Destination (Join-Path $Output 'Bastion.pdb') -Force }

$failures = foreach ($line in [IO.File]::ReadAllLines($manifest)) {
    $hash, $relative = $line -split '  ', 2
    $path = Join-Path $Output $relative.Replace('/', '\')
    if (-not (Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { $relative }
}
if ($failures) { throw "These files no longer match the embedded list: $($failures -join ', ')" }
Write-Host "Published $Rid to $Output with $($lines.Count) files listed."
