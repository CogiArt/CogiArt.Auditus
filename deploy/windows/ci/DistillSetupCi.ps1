# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: names and helpers of the setup checks (deploy\windows\ci\*Setup*.ps1), dot-sourced after DistillInstallCommon.ps1 is loaded
# by this file. The AppId is the frozen one of installer\Distill.iss (guard test WindowsSetupGuardTests).
#
# Windows PowerShell 5.1 compatible on purpose.

. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

$DistillCiAppId = '{78535666-E706-45C4-95E1-36C9A86BB505}'
$DistillCiSetupFolderName = 'KlacksDistillSetup'
$DistillCiShortcutName = 'Distill.lnk'
$DistillCiSetupTimeoutSeconds = 1800
$DistillCiUninstallTimeoutSeconds = 900
$DistillCiMillisecondsPerSecond = 1000

function Get-DistillCiSetupFolder { return (Join-Path (Get-DistillProgramFilesFolder) $DistillCiSetupFolderName) }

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
