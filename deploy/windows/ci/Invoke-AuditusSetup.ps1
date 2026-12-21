# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (job installer of .github/workflows/auditus-windows-bundle.yml): runs an Auditus setup silently (/VERYSILENT /SUPPRESSMSGBOXES
# /NORESTART /LOG) and checks the result: exit code 0, the uninstaller and the uninstall entry of the frozen AppId, the Start menu entry
# "Auditus" for all users. On a failure it prints the end of the setup log and the installation report of the setup's reports folder. Every
# installation report is copied to -ReportDirectory.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [Parameter(Mandatory = $true)][string]$LogPath,
    [Parameter(Mandatory = $true)][string]$ReportDirectory
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AuditusSetupCi.ps1')

New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$setup = (Resolve-Path -LiteralPath $SetupPath).Path
$exitCode = Invoke-AuditusCiProcess $setup @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$LogPath") $AuditusCiSetupTimeoutSeconds
$reports = Get-AuditusCiReports $AuditusCiInstallReportFilter
$reports | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $ReportDirectory -Force }
if ($exitCode -ne 0) {
    $reports | Select-Object -Last 1 | ForEach-Object { Get-Content -LiteralPath $_.FullName }
    Get-Content -LiteralPath $LogPath -Tail 60 -ErrorAction SilentlyContinue
    throw "The setup exited with $exitCode."
}
if (-not (Test-Path -LiteralPath (Get-AuditusCiUninstaller))) { throw 'The uninstaller is missing.' }
$entry = Get-ItemProperty -LiteralPath (Get-AuditusCiUninstallKey) -ErrorAction SilentlyContinue
if (-not $entry -or $entry.DisplayName -ne 'Auditus') { throw 'Auditus is not listed under the installed apps with its AppId.' }
if (-not (Test-Path -LiteralPath (Get-AuditusCiShortcutPath))) { throw 'The Start menu entry Auditus is missing.' }
Select-String -LiteralPath $LogPath -Pattern 'Runtime check|Finding:|exited with|Port check|Install script|stopped before' | ForEach-Object { $_.Line }
Write-Host "The setup installed Auditus $($entry.DisplayVersion)."
