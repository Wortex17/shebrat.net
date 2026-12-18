<#
.SYNOPSIS
Tags HEAD with the shebrat version it holds.

.DESCRIPTION
Creates the annotated tag v<Version> on HEAD. HEAD must already hold that version in its committed
Directory.Build.props; without -Version, the committed version is tagged.

If the version is already tagged on another commit, asks whether to move the tag to HEAD.
With -Unattended (or --unattended), fails instead of asking. If HEAD itself is already tagged, only warns.
Only local tags are checked. Nothing is committed, staged or pushed.

.EXAMPLE
.\tools\Tag-Version.ps1

.EXAMPLE
.\tools\Tag-Version.ps1 1.2.0

.EXAMPLE
.\tools\Tag-Version.ps1 --unattended
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Version,

    [switch]$Unattended,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Remaining
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Versioning.ps1')

# PowerShell passes --unattended on as a plain value instead of binding it to the switch.
$values = @(@($Version) + @($Remaining) | Where-Object { $_ })
if ($values -contains '--unattended') {
    $Unattended = $true
    $values = @($values | Where-Object { $_ -ne '--unattended' })
}
if ($values.Count -gt 1) {
    throw "Unexpected arguments: $($values[1..($values.Count - 1)] -join ' ')"
}
$Version = if ($values.Count) { $values[0] } else { '' }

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

$tagName = Get-VersionTagName $Version
$moveTag = $false
if (Test-TagExists $tagName) {
    $taggedHash = Invoke-Git rev-list -n 1 "refs/tags/$tagName"
    $taggedCommit = Invoke-Git log -1 '--format=%h %ad %s' '--date=short' $taggedHash
    if ($taggedHash -eq (Invoke-Git rev-parse HEAD)) {
        Write-Warning "HEAD is already tagged as ${tagName}: $taggedCommit"
        return
    }
    $message = "Version $Version is already tagged as $tagName on another commit: $taggedCommit"
    if ($Unattended) {
        throw $message
    }

    Write-Warning $message
    Write-Host "HEAD is: $(Invoke-Git log -1 '--format=%h %ad %s' '--date=short' HEAD)"
    $answer = Read-Host "Move $tagName to HEAD? (y/N)"
    if ($answer -notmatch '^\s*(y|yes)\s*$') {
        Write-Host "Left $tagName where it is."
        exit 1
    }
    $moveTag = $true
}

$working = Get-WorkingVersion
if ($working -and $working -ne $committed) {
    Write-Warning "The working copy holds version $working, but HEAD holds $committed. Tagging HEAD as $committed."
}

$commit = Invoke-Git rev-parse --short HEAD
if ($moveTag) {
    Invoke-Git tag --force -a $tagName -m "shebrat $Version" | Out-Null
    Write-Host "Moved $tagName to $commit. If it was already pushed, the remote still has the old one."
}
else {
    Invoke-Git tag -a $tagName -m "shebrat $Version" | Out-Null
    Write-Host "Tagged $commit as $tagName."
}
