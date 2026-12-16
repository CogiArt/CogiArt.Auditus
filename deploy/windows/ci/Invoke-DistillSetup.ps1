# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (job installer of .github/workflows/distill-windows-bundle.yml): runs a Distill setup silently (/VERYSILENT /SUPPRESSMSGBOXES
# /NORESTART /LOG) and checks the result: exit code 0, the uninstaller and the uninstall entry of the frozen AppId, the Start menu entry
# "Distill" for all users. On a failure it prints the end of the setup log and the installation report of the setup folder. Every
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
. (Join-Path $PSScriptRoot 'DistillSetupCi.ps1')

New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$setup = (Resolve-Path -LiteralPath $SetupPath).Path
$exitCode = Invoke-DistillCiProcess $setup @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$LogPath") $DistillCiSetupTimeoutSeconds
$setupFolder = Get-DistillCiSetupFolder
Get-ChildItem -LiteralPath $setupFolder -Filter 'Distill-Installation-Report-*.txt' -ErrorAction SilentlyContinue |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $ReportDirectory -Force }
if ($exitCode -ne 0) {
    Get-ChildItem -LiteralPath $setupFolder -Filter 'Distill-Installation-Report-*.txt' -ErrorAction SilentlyContinue | ForEach-Object { Get-Content -LiteralPath $_.FullName }
    Get-Content -LiteralPath $LogPath -Tail 60 -ErrorAction SilentlyContinue
    throw "The setup exited with $exitCode."
}
if (-not (Test-Path -LiteralPath (Join-Path $setupFolder 'unins000.exe'))) { throw 'The uninstaller is missing.' }
$entry = Get-ItemProperty -LiteralPath (Get-DistillCiUninstallKey) -ErrorAction SilentlyContinue
if (-not $entry -or $entry.DisplayName -ne 'Distill') { throw 'Distill is not listed under the installed apps with its AppId.' }
if (-not (Test-Path -LiteralPath (Get-DistillCiShortcutPath))) { throw 'The Start menu entry Distill is missing.' }
Select-String -LiteralPath $LogPath -Pattern 'Runtime check|Finding:|exited with|Port check|Install script' | ForEach-Object { $_.Line }
Write-Host "The setup installed Distill $($entry.DisplayVersion)."
