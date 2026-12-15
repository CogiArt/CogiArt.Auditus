# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Resets the way into Distill on this PC (spec section 6.4), the Windows counterpart of deploy/distill-reset-owner: runs
# Klacks.Distill.Api.exe --reset-owner (OwnerResetCommandLine) with the environment of the service KlacksDistill, so it reads the
# same database and secrets, and restarts the service after a confirmed reset. Administrator rights are the proof of ownership (they
# can read the secrets folder). Without -Reset it only tells whether an owner exists; -Reset removes the password, the authenticator,
# the recovery codes and every session; -ClearRecipient (with -Reset) also removes the notification recipient. It never prints a
# password or a secret.
#
# Example (elevated):
#   .\Reset-DistillOwner.ps1                         # does an owner exist?
#   .\Reset-DistillOwner.ps1 -Reset                  # reset, then set a new password on http://127.0.0.1:5080/
#   .\Reset-DistillOwner.ps1 -Reset -ClearRecipient  # also remove the notification recipient
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [switch]$Reset,
    [switch]$ClearRecipient
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$ResetSwitch = '--reset-owner'
$ConfirmSwitch = '--confirm'
$ClearRecipientSwitch = '--clear-recipient'

if (-not (Test-DistillAdministrator)) { throw 'Run this script in a PowerShell started as administrator.' }
if ($ClearRecipient -and -not $Reset) { throw '-ClearRecipient only works together with -Reset.' }

$executable = Join-Path (Get-DistillLayout).Current $DistillApiExecutable
if (-not (Test-Path -LiteralPath $executable)) { throw "Distill is not installed ($executable is missing)." }
$serviceKey = "HKLM:\SYSTEM\CurrentControlSet\Services\$DistillApiServiceName"
$environment = (Get-ItemProperty -Path $serviceKey -Name 'Environment' -ErrorAction SilentlyContinue).Environment
if (-not $environment) { throw "The service $DistillApiServiceName has no settings; run the installation again." }

$arguments = @($ResetSwitch)
if ($Reset) { $arguments += $ConfirmSwitch }
if ($ClearRecipient) { $arguments += $ClearRecipientSwitch }

$startInfo = New-Object System.Diagnostics.ProcessStartInfo $executable
$startInfo.Arguments = $arguments -join ' '
$startInfo.UseShellExecute = $false
$startInfo.WorkingDirectory = Split-Path -Parent $executable
foreach ($entry in $environment) {
    $pair = $entry.Split('=', 2)
    $startInfo.EnvironmentVariables[$pair[0]] = $pair[1]
}
$process = [System.Diagnostics.Process]::Start($startInfo)
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "The reset failed (exit code $($process.ExitCode)); nothing was restarted." }

if ($Reset) {
    $service = Get-Service -Name $DistillApiServiceName
    if ($service.Status -ne 'Stopped') {
        Write-DistillStep "Restarting service $DistillApiServiceName"
        Stop-Service -Name $DistillApiServiceName -Force
        $service.WaitForStatus('Stopped', $DistillServiceStopTimeout)
    }
    $service.Start()
    Write-Host "Open $(Get-DistillBaseUrl)/ and set a new owner password." -ForegroundColor Green
}
