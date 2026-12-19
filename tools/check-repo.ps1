<#
.SYNOPSIS
    Fails when the repository tracks a picture or build output.

.DESCRIPTION
    Pictures of the app are published with each release, not kept in git, and build
    output never belongs in the repository. The only pictures allowed are the ones the
    app needs to build, in src/Bastion.App/Assets. Run from anywhere inside the
    repository; CI runs it on every push.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$allowedPictureFolder = 'src/Bastion.App/Assets/'
$pictureExtensions = '.png', '.jpg', '.jpeg', '.gif', '.bmp', '.webp', '.ico', '.svg', '.tif', '.tiff', '.heic', '.avif'
$outputExtensions = '.dll', '.exe', '.pdb', '.zip', '.7z', '.nupkg', '.snupkg', '.msi', '.msix', '.appx'
$outputFolders = 'bin', 'obj', 'artifacts', '.e2e', 'TestResults', '.vs'

$root = (& git rev-parse --show-toplevel).Trim()
$files = & git -C $root ls-files
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed.' }

$problems = foreach ($file in $files) {
    $extension = [System.IO.Path]::GetExtension($file).ToLowerInvariant()
    $folders = $file.Split('/') | Select-Object -SkipLast 1

    if ($pictureExtensions -contains $extension -and -not $file.StartsWith($allowedPictureFolder, [System.StringComparison]::Ordinal)) {
        "$file - a picture outside $allowedPictureFolder"
    }
    elseif ($outputExtensions -contains $extension) {
        "$file - build output or a package"
    }
    elseif ($folders | Where-Object { $outputFolders -contains $_ }) {
        "$file - inside a build or local output folder"
    }
}

if ($problems) {
    Write-Host 'These files must not be committed:'
    $problems | ForEach-Object { Write-Host "  $_" }
    Write-Host 'Remove them with git rm --cached and add the folder to .gitignore if needed.'
    exit 1
}

Write-Host "Checked $(@($files).Count) tracked files: no pictures or build output."
