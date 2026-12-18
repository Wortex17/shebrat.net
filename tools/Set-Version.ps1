<#
.SYNOPSIS
Sets the shebrat version, or tags the commit that holds it.

.DESCRIPTION
Without -Tag, writes the version into Directory.Build.props at the repository root, which every project picks up.
Committing that change is left to you.

With -Tag, creates the annotated tag v<Version> on HEAD. HEAD must already hold that version in its committed
Directory.Build.props; without -Version, the committed version is tagged.

Nothing is ever committed or staged.

.EXAMPLE
.\tools\Set-Version.ps1 1.2.0

.EXAMPLE
.\tools\Set-Version.ps1 -Tag
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Version,

    [switch]$Tag
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Versioning.ps1')

function Write-VersionToProps([string]$NewVersion) {
    $utf8Bom = New-Object System.Text.UTF8Encoding($true)
    if (-not (Test-Path $script:PropsPath)) {
        $text = "<Project>`r`n  <PropertyGroup>`r`n    <Version>$NewVersion</Version>`r`n  </PropertyGroup>`r`n</Project>`r`n"
        [IO.File]::WriteAllText($script:PropsPath, $text, $utf8Bom)
        return
    }

    $text = [IO.File]::ReadAllText($script:PropsPath)
    $hasBom = [IO.File]::ReadAllBytes($script:PropsPath)[0] -eq 0xEF
    if ($text -match '<Version>[^<]*</Version>') {
        $text = [regex]::Replace($text, '<Version>[^<]*</Version>', "<Version>$NewVersion</Version>", 1)
    }
    else {
        $newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
        $group = "  <PropertyGroup>$newline    <Version>$NewVersion</Version>$newline  </PropertyGroup>$newline"
        $text = $text -replace '</Project>', "$group</Project>"
    }
    $encoding = if ($hasBom) { $utf8Bom } else { New-Object System.Text.UTF8Encoding($false) }
    [IO.File]::WriteAllText($script:PropsPath, $text, $encoding)
}

if ($Tag) {
    $committed = Get-CommittedVersion
    if (-not $committed) {
        throw "HEAD has no version in $script:PropsFileName. Set one and commit it before tagging."
    }
    if (-not $Version) {
        $Version = $committed
    }
    elseif ($Version -ne $committed) {
        throw "HEAD holds version $committed, not $Version. Commit the version change before tagging."
    }
    $working = Get-WorkingVersion
    if ($working -and $working -ne $committed) {
        Write-Warning "The working copy holds version $working, but HEAD holds $committed. Tagging HEAD as $committed."
    }

    $tagName = Get-VersionTagName $Version
    if (Test-TagExists $tagName) {
        throw "Tag $tagName already exists."
    }
    Invoke-Git tag -a $tagName -m "shebrat $Version" | Out-Null
    $commit = Invoke-Git rev-parse --short HEAD
    Write-Host "Tagged $commit as $tagName."
    return
}

if (-not $Version) {
    throw 'Give the version to set, eg. .\tools\Set-Version.ps1 1.2.0, or use -Tag.'
}
if (-not (Test-Version $Version)) {
    throw "'$Version' is not a version like 1.2.3 or 1.2.3-beta.1."
}
if (Test-TagExists (Get-VersionTagName $Version)) {
    throw "Version $Version is already tagged as $(Get-VersionTagName $Version)."
}

$previous = Get-WorkingVersion
Write-VersionToProps $Version
if ($previous) {
    Write-Host "Set version $previous -> $Version in $script:PropsFileName."
}
else {
    Write-Host "Set version $Version in $script:PropsFileName."
}
Write-Host "Commit the change, then run .\tools\Set-Version.ps1 -Tag to tag it."
