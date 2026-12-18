<#
.SYNOPSIS
Bumps the shebrat version by major, minor or patch and writes it with Set-Version.ps1.

.DESCRIPTION
Starts from the version in Directory.Build.props, else from the last version tag, else from 0.0.0.
Without a part given, asks which one to bump. A pre-release suffix is dropped by the bump.

Nothing is committed or tagged; commit the change, then run .\tools\Set-Version.ps1 -Tag.

.EXAMPLE
.\tools\Bump-Version.ps1 minor

.EXAMPLE
.\tools\Bump-Version.ps1
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('major', 'minor', 'patch')]
    [string]$Part
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Versioning.ps1')

$current = Get-WorkingVersion
if (-not $current) {
    $lastTag = Get-LastVersionTag
    $current = if ($lastTag) { $lastTag.Substring($script:TagPrefix.Length) } else { '0.0.0' }
}
if (-not ($current -match $script:VersionPattern)) {
    throw "The current version '$current' is not a version like 1.2.3."
}
$major = [int]$Matches[1]
$minor = [int]$Matches[2]
$patch = [int]$Matches[3]

$candidates = [ordered]@{
    major = "$($major + 1).0.0"
    minor = "$major.$($minor + 1).0"
    patch = "$major.$minor.$($patch + 1)"
}

if (-not $Part) {
    Write-Host "Current version: $current"
    $keys = @($candidates.Keys)
    for ($i = 0; $i -lt $keys.Count; $i++) {
        Write-Host ("  {0}) {1,-5} -> {2}" -f ($i + 1), $keys[$i], $candidates[$keys[$i]])
    }
    while (-not $Part) {
        $answer = (Read-Host 'Bump which part? (1-3 or major/minor/patch, empty to cancel)').Trim().ToLowerInvariant()
        if (-not $answer) {
            Write-Host 'Cancelled.'
            return
        }
        if ($answer -match '^[1-3]$') {
            $Part = $keys[[int]$answer - 1]
        }
        elseif ($candidates.Contains($answer)) {
            $Part = $answer
        }
    }
}

& (Join-Path $PSScriptRoot 'Set-Version.ps1') -Version $candidates[$Part]
