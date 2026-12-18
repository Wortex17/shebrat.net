<#
.SYNOPSIS
Shared helpers for the versioning scripts in this folder. Dot-source it; it does nothing on its own.
#>

$script:RepoRoot = Split-Path $PSScriptRoot -Parent
$script:PropsFileName = 'Directory.Build.props'
$script:PropsPath = Join-Path $script:RepoRoot $script:PropsFileName
$script:VersionPattern = '^(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.-]+)?$'
$script:TagPrefix = 'v'

function Invoke-Git {
    $previousEncoding = [Console]::OutputEncoding
    try {
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $output = & git -C $script:RepoRoot @args
    }
    finally {
        [Console]::OutputEncoding = $previousEncoding
    }
    if ($LASTEXITCODE -ne 0) {
        throw "git $($args -join ' ') failed with exit code $LASTEXITCODE."
    }
    $output
}

function Test-Version([string]$Version) {
    $Version -match $script:VersionPattern
}

function Get-VersionTagName([string]$Version) {
    "$script:TagPrefix$Version"
}

function Get-VersionFromProps([string]$Text) {
    if ($Text -match '<Version>\s*([^<]+?)\s*</Version>') {
        return $Matches[1]
    }
    $null
}

function Get-WorkingVersion {
    if (-not (Test-Path $script:PropsPath)) {
        return $null
    }
    Get-VersionFromProps ([IO.File]::ReadAllText($script:PropsPath))
}

function Get-CommittedVersion {
    $listed = Invoke-Git ls-tree --name-only HEAD $script:PropsFileName
    if (-not $listed) {
        return $null
    }
    Get-VersionFromProps ((Invoke-Git show "HEAD:$script:PropsFileName") -join "`n")
}

function Test-TagExists([string]$TagName) {
    [bool](Invoke-Git tag --list $TagName)
}

function Get-LastVersionTag {
    # Highest version tag reachable from HEAD; tags that are not plain versions are ignored.
    $tags = Invoke-Git tag --list "$script:TagPrefix*" --merged HEAD --sort=-v:refname
    foreach ($tag in @($tags)) {
        if ((Test-Version $tag.Substring($script:TagPrefix.Length))) {
            return $tag
        }
    }
    $null
}

function Get-ShebratPackages {
    # The projects listed in the solution, as folder paths relative to the repository root.
    $solution = Get-ChildItem -Path $script:RepoRoot -Filter '*.slnx' | Select-Object -First 1
    if (-not $solution) {
        throw "No .slnx solution found in $script:RepoRoot."
    }
    [xml]$xml = Get-Content -Raw -Path $solution.FullName
    $xml.SelectNodes('//Project') |
        ForEach-Object { ($_.GetAttribute('Path') -replace '\\', '/') } |
        ForEach-Object { $_.Substring(0, $_.LastIndexOf('/')) } |
        Sort-Object -Unique
}
