# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: uninstalls Distill through the uninstaller of the setup (unins000.exe /VERYSILENT /SUPPRESSMSGBOXES, with -RemoveData also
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
. (Join-Path $PSScriptRoot 'DistillSetupCi.ps1')

$ClusterVersionFile = 'PG_VERSION'

$layout = Get-DistillLayout
$arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', "/LOG=$LogPath")
if ($RemoveData) { $arguments += '/REMOVEDATA' }
$exitCode = Invoke-DistillCiProcess (Join-Path (Get-DistillCiSetupFolder) 'unins000.exe') $arguments $DistillCiUninstallTimeoutSeconds
if ($exitCode -ne 0) {
    Get-ChildItem -LiteralPath (Get-DistillCiSetupFolder) -Filter 'Distill-Uninstall-Report-*.txt' -ErrorAction SilentlyContinue | ForEach-Object { Get-Content -LiteralPath $_.FullName }
    Get-Content -LiteralPath $LogPath -Tail 40 -ErrorAction SilentlyContinue
    throw "The uninstaller exited with $exitCode."
}
foreach ($name in $DistillServiceNames) { if (Get-Service -Name $name -ErrorAction SilentlyContinue) { throw "Service $name is still registered." } }
if (Test-Path -LiteralPath $layout.ProgramRoot) { throw 'The program folder is still there.' }
if (Test-Path -LiteralPath (Get-DistillCiUninstallKey)) { throw 'Distill is still listed under the installed apps.' }
if (Test-Path -LiteralPath (Get-DistillCiShortcutPath)) { throw 'The Start menu entry is still there.' }
if ($RemoveData) {
    if (Test-Path -LiteralPath $layout.DataRoot) { throw 'The data folder is still there after /REMOVEDATA.' }
    Write-Host 'The uninstaller removed Distill and, with /REMOVEDATA, its data.'
}
else {
    if (-not (Test-Path -LiteralPath (Join-Path $layout.PgData $ClusterVersionFile))) { throw 'The silent uninstaller removed the database.' }
    Write-Host 'The uninstaller removed Distill and kept its data.'
}
