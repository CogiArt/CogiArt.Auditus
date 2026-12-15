# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: runs the package install a second time and checks that it kept the database port, the secrets and the key ring
# certificate (compared with the state Get-DistillInstallState.ps1 wrote after the first install) and that /health answers again.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PackageDirectory,
    [Parameter(Mandatory = $true)][string]$FirstStatePath,
    [Parameter(Mandatory = $true)][string]$ReportPath
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

$global:LASTEXITCODE = 0
& (Join-Path $PackageDirectory 'scripts\Install-DistillPackage.ps1') -Unattended -ReportPath $ReportPath
if ($LASTEXITCODE -ne 0) { throw "The second install failed (exit code $LASTEXITCODE)." }

$secondState = [System.IO.Path]::ChangeExtension($FirstStatePath, '.second.json')
& (Join-Path $PSScriptRoot 'Get-DistillInstallState.ps1') -OutputPath $secondState
if ((Get-Content -Raw -LiteralPath $secondState).Trim() -ne (Get-Content -Raw -LiteralPath $FirstStatePath).Trim()) {
    throw 'The second install changed the port or a secret file (the hashes stay out of the log).'
}
$health = Invoke-WebRequest -UseBasicParsing -Uri (Get-DistillHealthUrl)
if ($health.StatusCode -ne 200) { throw "/health answered $($health.StatusCode) after the second install." }
Write-Host 'The second install kept the port, the secrets and the certificate.'
