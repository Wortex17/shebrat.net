<#
.SYNOPSIS
Counts and lists the commits per shebrat package since the last version tag.

.DESCRIPTION
The packages are the projects listed in the solution. A commit counts for every package whose folder it touches;
commits that touch no package are listed under "Other".
Without -Since, compares against the highest version tag reachable from HEAD, or the whole history if there is none.

.EXAMPLE
.\tools\Get-PackageChanges.ps1

.EXAMPLE
.\tools\Get-PackageChanges.ps1 -Since v1.0.0 -CountOnly
#>
[CmdletBinding()]
param(
    [string]$Since,

    [switch]$CountOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Versioning.ps1')

function Get-Commits([string]$Range, [string[]]$Paths) {
    $gitArgs = @('log', '--format=%H%x09%h %ad %s', '--date=short', $Range)
    if ($Paths) {
        $gitArgs += '--'
        $gitArgs += $Paths
    }
    foreach ($line in @(Invoke-Git @gitArgs)) {
        if ($line) {
            $hash, $summary = $line -split "`t", 2
            [pscustomobject]@{ Hash = $hash; Summary = $summary }
        }
    }
}

function Write-Group([string]$Name, [object[]]$Commits) {
    $count = @($Commits).Count
    $color = if ($count) { 'White' } else { 'DarkGray' }
    Write-Host ("{0,-32} {1,4}" -f $Name, $count) -ForegroundColor $color
    if (-not $CountOnly) {
        foreach ($commit in $Commits) {
            Write-Host "    $($commit.Summary)"
        }
    }
}

if (-not $Since) {
    $Since = Get-LastVersionTag
}
if ($Since) {
    $range = "$Since..HEAD"
    Write-Host "Commits since $Since"
}
else {
    $range = 'HEAD'
    Write-Host 'No version tag found; commits in the whole history'
}
Write-Host ''

$all = @(Get-Commits $range)
$inPackages = @{}
foreach ($package in Get-ShebratPackages) {
    $commits = @(Get-Commits $range @("$package/"))
    foreach ($commit in $commits) {
        $inPackages[$commit.Hash] = $true
    }
    Write-Group $package $commits
}
Write-Group 'Other' @($all | Where-Object { -not $inPackages.ContainsKey($_.Hash) })

Write-Host ''
Write-Host ("{0,-32} {1,4}" -f 'Total', $all.Count)
