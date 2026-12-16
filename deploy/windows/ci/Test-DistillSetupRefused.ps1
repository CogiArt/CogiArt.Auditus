# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: a setup that must not run on this PC (the x64 setup on ARM64 Windows, spec section 4) ends silently with a non-zero exit
# code and leaves nothing behind: no program folder, no setup folder, no uninstall entry, no service.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [Parameter(Mandatory = $true)][string]$LogPath
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillSetupCi.ps1')

$RefusalTimeoutSeconds = 300

$exitCode = Invoke-DistillCiProcess (Resolve-Path -LiteralPath $SetupPath).Path @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$LogPath") $RefusalTimeoutSeconds
Get-Content -LiteralPath $LogPath -Tail 20 -ErrorAction SilentlyContinue
if ($exitCode -eq 0) { throw 'The setup ran on a PC it must refuse.' }
if (Test-Path -LiteralPath (Get-DistillLayout).ProgramRoot) { throw 'The refused setup created the program folder.' }
if (Test-Path -LiteralPath (Get-DistillCiSetupFolder)) { throw 'The refused setup created the setup folder.' }
if (Test-Path -LiteralPath (Get-DistillCiUninstallKey)) { throw 'The refused setup registered Distill.' }
foreach ($name in $DistillServiceNames) { if (Get-Service -Name $name -ErrorAction SilentlyContinue) { throw "The refused setup registered $name." } }
Write-Host "The setup refused this PC (exit code $exitCode) and changed nothing."
