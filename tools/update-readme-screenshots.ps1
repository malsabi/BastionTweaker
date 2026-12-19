<#
.SYNOPSIS
    Puts the links to the latest release's pictures into the README.

.DESCRIPTION
    Replaces whatever is between <!-- screenshots:start --> and <!-- screenshots:end -->
    with pictures of every page, each following the reader's light or dark GitHub theme.
    The links point at releases/latest/download, so they always show the newest release's
    pictures and the README changes only when the list of pages does. The Release workflow
    runs it after capture-screenshots.ps1; before the first release the README has no
    pictures. Prints whether the README changed.

.EXAMPLE
    ./tools/update-readme-screenshots.ps1 -Readme README.md -Repository owner/BastionTweaker
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Readme,
    [Parameter(Mandatory = $true)][string]$Repository
)

$ErrorActionPreference = 'Stop'

# The same page names capture-screenshots.ps1 saves, with the caption under each.
$pages = [ordered]@{
    'home'         = 'Home'
    'clean'        = 'Clean'
    'startup'      = 'Startup'
    'services'     = 'Services'
    'apps'         = 'Apps'
    'tweaks'       = 'Tweaks'
    'locked-files' = 'Locked files'
    'history'      = 'History'
    'settings'     = 'Settings'
}
$startMarker = '<!-- screenshots:start -->'
$endMarker = '<!-- screenshots:end -->'
$base = "https://github.com/$Repository/releases/latest/download"

function Get-Picture([string]$page, [string]$caption, [int]$width) {
    @(
        '<picture>'
        "  <source media=`"(prefers-color-scheme: dark)`" srcset=`"$base/$page-dark.png`">"
        "  <img src=`"$base/$page-light.png`" alt=`"Bastion Tweaker, $caption page, showing sample data`" width=`"$width`">"
        '</picture>'
    ) -join "`n"
}

$lines = @($startMarker, '<p align="center">', (Get-Picture 'home' 'Home' 900), '</p>', '', '<details>', '<summary>More pages</summary>', '')
foreach ($page in $pages.Keys | Where-Object { $_ -ne 'home' }) {
    $lines += "**$($pages[$page])**"
    $lines += ''
    $lines += Get-Picture $page $pages[$page] 900
    $lines += ''
}
$lines += '</details>'
$lines += ''
$lines += 'The pictures show sample data from a fictional PC. Start Bastion with `--sample-data` to see it yourself.'
$lines += $endMarker
$block = $lines -join "`n"

$path = (Resolve-Path $Readme).Path
$text = [System.IO.File]::ReadAllText($path)
$start = $text.IndexOf($startMarker, [System.StringComparison]::Ordinal)
$end = $text.IndexOf($endMarker, [System.StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt $start) { throw "$Readme has no $startMarker ... $endMarker block." }

$newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
$updated = $text.Substring(0, $start) + $block.Replace("`n", $newline) + $text.Substring($end + $endMarker.Length)
if ($updated -ceq $text) {
    Write-Host 'README already links to the release pictures.'
    return
}

[System.IO.File]::WriteAllText($path, $updated, (New-Object System.Text.UTF8Encoding $false))
Write-Host 'README now links to the release pictures.'
