# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: installs once more and checks that the installation kept the database port, the secrets, the key ring certificate and the
# setup code (the state Get-AuditusInstallState.ps1 wrote after the first install, -FirstStatePath, against the state after this one,
# written to -SecondStatePath) and that /health answers again.
# With -PackageDirectory it runs the package's Install-AuditusPackage.ps1 with -ReportPath (job install, P3); with -SetupPath it runs
# the setup silently through Invoke-AuditusSetup.ps1 with the setup log -LogPath, the installation reports going next to it (job
# installer, P4: a second run of the same setup, or a new installation after an uninstall that kept the data).
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding(DefaultParameterSetName = 'Package')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][string]$PackageDirectory,
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][string]$ReportPath,
    [Parameter(Mandatory = $true, ParameterSetName = 'Setup')][string]$SetupPath,
    [Parameter(Mandatory = $true, ParameterSetName = 'Setup')][string]$LogPath,
    [Parameter(Mandatory = $true)][string]$FirstStatePath,
    [Parameter(Mandatory = $true)][string]$SecondStatePath
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'AuditusInstallCommon.ps1')

if ($PSCmdlet.ParameterSetName -eq 'Setup') {
    & (Join-Path $PSScriptRoot 'Invoke-AuditusSetup.ps1') -SetupPath $SetupPath -LogPath $LogPath -ReportDirectory (Split-Path -Parent $LogPath)
}
else {
    $global:LASTEXITCODE = 0
    & (Join-Path (Join-Path $PackageDirectory $AuditusScriptsFolderName) 'Install-AuditusPackage.ps1') -Unattended -ReportPath $ReportPath
    if ($LASTEXITCODE -ne 0) { throw "The second install failed (exit code $LASTEXITCODE)." }
}

& (Join-Path $PSScriptRoot 'Get-AuditusInstallState.ps1') -OutputPath $SecondStatePath
if ((Get-Content -Raw -LiteralPath $SecondStatePath).Trim() -ne (Get-Content -Raw -LiteralPath $FirstStatePath).Trim()) {
    throw 'The new install changed the port, a secret file or the setup code (the hashes stay out of the log).'
}
$health = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusHealthUrl)
if ($health.StatusCode -ne 200) { throw "/health answered $($health.StatusCode) after the new install." }
Write-Host 'The new install kept the port, the secrets, the certificate and the setup code.'
