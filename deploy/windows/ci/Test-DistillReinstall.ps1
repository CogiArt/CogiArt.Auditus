# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: installs once more and checks that the installation kept the database port, the secrets, the key ring certificate and the
# setup code (compared with the state Get-DistillInstallState.ps1 wrote after the first install) and that /health answers again.
# With -PackageDirectory it runs the package's Install-DistillPackage.ps1 (job install, P3); with -SetupPath it runs the setup silently
# through Invoke-DistillSetup.ps1 (job installer, P4: a second run of the same setup, or a new installation after an uninstall that
# kept the data).
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding(DefaultParameterSetName = 'Package')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][string]$PackageDirectory,
    [Parameter(Mandatory = $true, ParameterSetName = 'Setup')][string]$SetupPath,
    [Parameter(Mandatory = $true)][string]$FirstStatePath,
    [Parameter(Mandatory = $true)][string]$ReportPath
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

if ($PSCmdlet.ParameterSetName -eq 'Setup') {
    & (Join-Path $PSScriptRoot 'Invoke-DistillSetup.ps1') -SetupPath $SetupPath -LogPath $ReportPath -ReportDirectory (Split-Path -Parent $ReportPath)
}
else {
    $global:LASTEXITCODE = 0
    & (Join-Path $PackageDirectory 'scripts\Install-DistillPackage.ps1') -Unattended -ReportPath $ReportPath
    if ($LASTEXITCODE -ne 0) { throw "The second install failed (exit code $LASTEXITCODE)." }
}

$secondState = [System.IO.Path]::ChangeExtension($FirstStatePath, '.' + [System.IO.Path]::GetFileNameWithoutExtension($ReportPath) + '.json')
& (Join-Path $PSScriptRoot 'Get-DistillInstallState.ps1') -OutputPath $secondState
if ((Get-Content -Raw -LiteralPath $secondState).Trim() -ne (Get-Content -Raw -LiteralPath $FirstStatePath).Trim()) {
    throw 'The new install changed the port, a secret file or the setup code (the hashes stay out of the log).'
}
$health = Invoke-WebRequest -UseBasicParsing -Uri (Get-DistillHealthUrl)
if ($health.StatusCode -ne 200) { throw "/health answered $($health.StatusCode) after the new install." }
Write-Host 'The new install kept the port, the secrets, the certificate and the setup code.'
