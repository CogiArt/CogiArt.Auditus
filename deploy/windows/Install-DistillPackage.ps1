# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Entry point of a Distill package folder: asks for administrator rights itself, removes the download mark of the package files and
# runs Install-Distill.ps1 with the parts that ship in the package. Everything it prints goes into a report: -ReportPath, else next to
# the package, else on the desktop when the package folder is read-only. Modelled on Klacks.Api
# deploy/native/windows/Install-KlacksPackage.ps1 (without the country question: Distill has no region profiles).
#
# Package layout (built by the package step of P4; the CI install job lays it out the same way):
#   <package>\bundle\                 the bundle folder of build-windows-bundle.ps1 (RELEASE, app\, stt\)
#   <package>\pgsql\{bin,lib,share}   PostgreSQL of Save-DistillPayload.ps1
#   <package>\vc_redist.<arch>.exe    Visual C++ redistributable of Save-DistillPayload.ps1
#   <package>\scripts\                this script and the other install scripts
#
# Setup.exe (P4) runs it hidden with -Unattended (no pause), -ReportPath, -StatusFile (progress lines; the last line is READY,
# COMPLETED or FAILED), -HealthTimeoutSeconds and -RuntimeMinimum (the runtime pin of the setup). DISTILL_NO_PAUSE (CI) also skips
# the pause.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [switch]$Unattended,
    [string]$ReportPath = '',
    [string]$StatusFile = '',
    [int]$HealthTimeoutSeconds = 0,
    [string]$RuntimeMinimum = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$NoPauseVariable = 'DISTILL_NO_PAUSE'
$CompletedMarker = 'COMPLETED'
$FailedMarker = 'FAILED'

function Write-StatusOnce([string]$Marker) {
    if (-not $StatusFile) { return }
    try {
        $last = Get-Content -Path $StatusFile -Tail 1 -ErrorAction SilentlyContinue
        if ($last -ne $DistillReadyMarker) { Add-Content -Path $StatusFile -Value $Marker -Encoding Ascii }
    }
    catch { }
}

function Test-Interactive { -not ($Unattended -or [Environment]::GetEnvironmentVariable($NoPauseVariable)) }

function Wait-ForKey { if (Test-Interactive) { Read-Host 'Press Enter to close this window' | Out-Null } }

if (-not (Test-DistillAdministrator)) {
    # A second window with administrator rights runs the installation with every parameter of this call; this one waits for it and
    # ends with its exit code, so a caller (Setup.exe, CI) sees the result (origin: Install-KlacksPackage.ps1, which does not wait).
    $elevatedArguments = ConvertTo-DistillRelaunchArguments $PSCommandPath $PSBoundParameters
    try {
        $elevated = Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList $elevatedArguments -Verb RunAs -Wait -PassThru
    }
    catch {
        Write-Host 'Distill needs administrator rights. Please start the installation again and confirm the Windows prompt with "Yes".' -ForegroundColor Red
        Wait-ForKey
        exit 1
    }
    exit $elevated.ExitCode
}

$packageRoot = Split-Path -Parent $PSScriptRoot
$reportName = "Distill-Installation-Report-$(Get-Date -Format 'yyyyMMdd-HHmmss').txt"
if ($ReportPath) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $ReportPath) | Out-Null
}
else {
    $ReportPath = Join-Path $packageRoot $reportName
    try { [System.IO.File]::WriteAllText($ReportPath, '') } catch { $ReportPath = Join-Path ([Environment]::GetFolderPath('Desktop')) $reportName }
}
if ($StatusFile) { $env:DISTILL_STATUS_FILE = $StatusFile }

$failed = $false
Start-Transcript -Path $ReportPath | Out-Null
try {
    Get-ChildItem -Recurse -File $packageRoot | Unblock-File
    $bundle = Join-Path $packageRoot $DistillPackageBundleFolderName
    $rid = (Read-DistillRelease (Join-Path $bundle $DistillReleaseFileName)).Rid
    $arguments = @{
        BundleDirectory   = $bundle
        PostgresDirectory = (Join-Path $packageRoot $DistillPostgresFolderName)
        VcRedistPath      = (Join-Path $packageRoot "vc_redist.$($rid.Substring('win-'.Length)).exe")
    }
    if ($HealthTimeoutSeconds -gt 0) { $arguments.HealthTimeoutSeconds = $HealthTimeoutSeconds }
    if ($RuntimeMinimum) { $arguments.RuntimeMinimum = $RuntimeMinimum }
    & (Join-Path $PSScriptRoot 'Install-Distill.ps1') @arguments
    Write-StatusOnce $CompletedMarker
}
catch {
    $failed = $true
    Write-StatusOnce $FailedMarker
    Write-Host "INSTALLATION FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host $_.ScriptStackTrace
}
finally {
    Write-Host "Report: $ReportPath"
    Stop-Transcript | Out-Null
}

Wait-ForKey
if ($failed) { exit 1 }
