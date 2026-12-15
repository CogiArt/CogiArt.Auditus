# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: uninstalls twice. The first run must remove every service and the program folder and keep the database; the second, with
# -RemoveData, must remove the data folder too.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$ReportDirectory)

$ErrorActionPreference = 'Stop'
$scripts = Split-Path -Parent $PSScriptRoot
. (Join-Path $scripts 'DistillInstallCommon.ps1')

$ClusterVersionFile = 'PG_VERSION'

$layout = Get-DistillLayout
$uninstall = Join-Path $scripts 'Uninstall-Distill.ps1'

$global:LASTEXITCODE = 0
& $uninstall -LogPath (Join-Path $ReportDirectory 'uninstall-1.txt')
if ($LASTEXITCODE -ne 0) { throw "The uninstaller failed (exit code $LASTEXITCODE)." }
foreach ($name in $DistillServiceNames) { if (Get-Service -Name $name -ErrorAction SilentlyContinue) { throw "Service $name is still registered." } }
if (Test-Path -LiteralPath $layout.ProgramRoot) { throw 'The program folder is still there.' }
if (-not (Test-Path -LiteralPath (Join-Path $layout.PgData $ClusterVersionFile))) { throw 'The uninstaller removed the database.' }

$global:LASTEXITCODE = 0
& $uninstall -RemoveData -LogPath (Join-Path $ReportDirectory 'uninstall-2.txt')
if ($LASTEXITCODE -ne 0) { throw "The uninstaller with -RemoveData failed (exit code $LASTEXITCODE)." }
if (Test-Path -LiteralPath $layout.DataRoot) { throw 'The data folder is still there after -RemoveData.' }
Write-Host 'Uninstall kept the data, -RemoveData removed it.'
