# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: names and helpers of the setup checks (deploy\windows\ci\*Setup*.ps1), dot-sourced after AuditusInstallCommon.ps1 is loaded
# by this file. The AppId, the setup folder and the report names are the ones of installer\Auditus.iss (guard test WindowsSetupGuardTests).
#
# Windows PowerShell 5.1 compatible on purpose.

. (Join-Path (Split-Path -Parent $PSScriptRoot) 'AuditusInstallCommon.ps1')

$AuditusCiAppId = '{78535666-E706-45C4-95E1-36C9A86BB505}'
$AuditusCiSetupFolderName = 'CogiArtAuditusSetup'
$AuditusCiShortcutName = 'Auditus.lnk'
$AuditusCiUninstallerName = 'unins000.exe'
# The setup's reports (installer\Auditus.iss ReportsFolder, InstallReportPrefix, UninstallReportPrefix), readable by administrators only.
$AuditusCiReportsFolderName = 'reports'
$AuditusCiInstallReportFilter = 'Auditus-Installation-Report-*.txt'
$AuditusCiUninstallReportFilter = 'Auditus-Uninstall-Report-*.txt'
$AuditusCiSetupTimeoutSeconds = 1800
$AuditusCiUninstallTimeoutSeconds = 900
$AuditusCiMillisecondsPerSecond = 1000

function Get-AuditusCiSetupFolder { return (Join-Path (Get-AuditusProgramFilesFolder) $AuditusCiSetupFolderName) }

function Get-AuditusCiReportsFolder { return (Join-Path (Get-AuditusCiSetupFolder) $AuditusCiReportsFolderName) }

function Get-AuditusCiUninstaller { return (Join-Path (Get-AuditusCiSetupFolder) $AuditusCiUninstallerName) }

# The reports of the setup that match the filter (installation or uninstallation), oldest first.
function Get-AuditusCiReports([string]$Filter) {
    return @(Get-ChildItem -LiteralPath (Get-AuditusCiReportsFolder) -Filter $Filter -ErrorAction SilentlyContinue | Sort-Object Name)
}

function Get-AuditusCiUninstallKey { return "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$($AuditusCiAppId)_is1" }

function Get-AuditusCiShortcutPath { return (Join-Path ([Environment]::GetFolderPath('CommonPrograms')) $AuditusCiShortcutName) }

# Starts a program, waits at most the given seconds (a setup that waits for a hidden message box would hang the job) and returns its
# exit code; a program still running then is ended and reported.
function Invoke-AuditusCiProcess([string]$FilePath, [string[]]$ArgumentList, [int]$TimeoutSeconds) {
    $process = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru
    # Windows PowerShell 5.1 reports no exit code of a process whose handle was never opened.
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutSeconds * $AuditusCiMillisecondsPerSecond)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "$FilePath did not end within $TimeoutSeconds seconds."
    }
    return $process.ExitCode
}
