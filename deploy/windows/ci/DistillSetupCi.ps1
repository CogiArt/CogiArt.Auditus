# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: names and helpers of the setup checks (deploy\windows\ci\*Setup*.ps1), dot-sourced after DistillInstallCommon.ps1 is loaded
# by this file. The AppId, the setup folder and the report names are the ones of installer\Distill.iss (guard test WindowsSetupGuardTests).
#
# Windows PowerShell 5.1 compatible on purpose.

. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

$DistillCiAppId = '{78535666-E706-45C4-95E1-36C9A86BB505}'
$DistillCiSetupFolderName = 'KlacksDistillSetup'
$DistillCiShortcutName = 'Distill.lnk'
$DistillCiUninstallerName = 'unins000.exe'
# The setup's reports (installer\Distill.iss ReportsFolder, InstallReportPrefix, UninstallReportPrefix), readable by administrators only.
$DistillCiReportsFolderName = 'reports'
$DistillCiInstallReportFilter = 'Distill-Installation-Report-*.txt'
$DistillCiUninstallReportFilter = 'Distill-Uninstall-Report-*.txt'
$DistillCiSetupTimeoutSeconds = 1800
$DistillCiUninstallTimeoutSeconds = 900
$DistillCiMillisecondsPerSecond = 1000

function Get-DistillCiSetupFolder { return (Join-Path (Get-DistillProgramFilesFolder) $DistillCiSetupFolderName) }

function Get-DistillCiReportsFolder { return (Join-Path (Get-DistillCiSetupFolder) $DistillCiReportsFolderName) }

function Get-DistillCiUninstaller { return (Join-Path (Get-DistillCiSetupFolder) $DistillCiUninstallerName) }

# The reports of the setup that match the filter (installation or uninstallation), oldest first.
function Get-DistillCiReports([string]$Filter) {
    return @(Get-ChildItem -LiteralPath (Get-DistillCiReportsFolder) -Filter $Filter -ErrorAction SilentlyContinue | Sort-Object Name)
}

function Get-DistillCiUninstallKey { return "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$($DistillCiAppId)_is1" }

function Get-DistillCiShortcutPath { return (Join-Path ([Environment]::GetFolderPath('CommonPrograms')) $DistillCiShortcutName) }

# Starts a program, waits at most the given seconds (a setup that waits for a hidden message box would hang the job) and returns its
# exit code; a program still running then is ended and reported.
function Invoke-DistillCiProcess([string]$FilePath, [string[]]$ArgumentList, [int]$TimeoutSeconds) {
    $process = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru
    # Windows PowerShell 5.1 reports no exit code of a process whose handle was never opened.
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutSeconds * $DistillCiMillisecondsPerSecond)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "$FilePath did not end within $TimeoutSeconds seconds."
    }
    return $process.ExitCode
}
