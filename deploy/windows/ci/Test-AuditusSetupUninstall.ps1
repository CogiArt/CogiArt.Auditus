# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: uninstalls Auditus through the uninstaller of the setup (unins000.exe /VERYSILENT /SUPPRESSMSGBOXES, with -RemoveData also
# /REMOVEDATA) and checks: exit code 0, every service gone, the program folder, the uninstall entry and the Start menu entry gone;
# without -RemoveData the database is still there (a silent uninstallation never asks and keeps the data), with -RemoveData the data
# folder is gone.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$LogPath,
    [switch]$RemoveData
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AuditusSetupCi.ps1')

$ClusterVersionFile = 'PG_VERSION'

$layout = Get-AuditusLayout
$arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', "/LOG=$LogPath")
if ($RemoveData) { $arguments += '/REMOVEDATA' }
$exitCode = Invoke-AuditusCiProcess (Get-AuditusCiUninstaller) $arguments $AuditusCiUninstallTimeoutSeconds
if ($exitCode -ne 0) {
    Get-AuditusCiReports $AuditusCiUninstallReportFilter | Select-Object -Last 1 | ForEach-Object { Get-Content -LiteralPath $_.FullName }
    Get-Content -LiteralPath $LogPath -Tail 40 -ErrorAction SilentlyContinue
    throw "The uninstaller exited with $exitCode."
}
foreach ($name in $AuditusServiceNames) { if (Get-Service -Name $name -ErrorAction SilentlyContinue) { throw "Service $name is still registered." } }
if (Test-Path -LiteralPath $layout.ProgramRoot) { throw 'The program folder is still there.' }
if (Test-Path -LiteralPath (Get-AuditusCiUninstallKey)) { throw 'Auditus is still listed under the installed apps.' }
if (Test-Path -LiteralPath (Get-AuditusCiShortcutPath)) { throw 'The Start menu entry is still there.' }
if ($RemoveData) {
    if (Test-Path -LiteralPath $layout.DataRoot) { throw 'The data folder is still there after /REMOVEDATA.' }
    Write-Host 'The uninstaller removed Auditus and, with /REMOVEDATA, its data.'
}
else {
    if (-not (Test-Path -LiteralPath (Join-Path $layout.PgData $ClusterVersionFile))) { throw 'The silent uninstaller removed the database.' }
    Write-Host 'The uninstaller removed Auditus and kept its data.'
}
