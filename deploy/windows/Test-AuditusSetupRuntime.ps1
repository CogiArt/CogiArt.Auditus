# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Check of the setup (installer\Auditus.iss) before it changes anything, and again after each Microsoft runtime installer: are the
# .NET frameworks Auditus needs installed at or above the minimums of the bundle's RELEASE (-ReleasePath)? The rule is the one of
# Install-Auditus.ps1 (Get-AuditusReleaseMinimums, Get-AuditusDotnetRoot, Get-AuditusMissingRuntimes), so the setup and the install
# script never disagree. The pin of the package (runtime.json) is only what the setup installs when a framework is missing; a PC with a
# framework at or above the RELEASE minimum installs nothing and downloads nothing.
# Writes to -ResultPath:
#   <dotnet folder>                               always the first line: the folder the check read
#   <framework>|<minimum>                         one line per missing framework
# Exit code $AuditusCheckPassed = nothing missing, $AuditusCheckFound = at least one missing, $AuditusCheckFailed = the check itself
# failed (the reason is the only line). Reads only; changes nothing.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ReleasePath,
    [Parameter(Mandatory = $true)][string]$ResultPath
)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'

# The exit code of a failure before AuditusInstallCommon.ps1 is loaded; equal to $AuditusCheckFailed (guard test).
$LoadFailedExitCode = 2

try {
    . (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')
}
catch {
    try { [System.IO.File]::WriteAllText($ResultPath, $_.Exception.Message, (New-Object System.Text.ASCIIEncoding)) } catch { }
    exit $LoadFailedExitCode
}

try {
    $release = Read-AuditusRelease $ReleasePath
    $root = Get-AuditusDotnetRoot $release.Rid
    $missing = Get-AuditusMissingRuntimes $root (Get-AuditusReleaseMinimums $release)
    $lines = @($root)
    foreach ($framework in $AuditusRequiredFrameworks) {
        if ($missing.ContainsKey($framework)) { $lines += (@($framework, $missing[$framework]) -join $AuditusCheckFieldSeparator) }
    }
    [System.IO.File]::WriteAllLines($ResultPath, [string[]]$lines, (New-Object System.Text.ASCIIEncoding))
    if ($missing.Count -gt 0) { exit $AuditusCheckFound }
    exit $AuditusCheckPassed
}
catch {
    try { [System.IO.File]::WriteAllText($ResultPath, $_.Exception.Message, (New-Object System.Text.ASCIIEncoding)) } catch { }
    exit $AuditusCheckFailed
}
