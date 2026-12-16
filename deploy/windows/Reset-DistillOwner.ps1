# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Resets the way into Distill on this PC (spec section 6.4), the Windows counterpart of deploy/distill-reset-owner: runs
# Klacks.Distill.Api.exe --reset-owner (OwnerResetCommandLine) with the environment of the service KlacksDistill, so it reads the
# same database and secrets, and restarts the service after a confirmed reset. Administrator rights are the proof of ownership (they
# can read the secrets folder). Without -Reset it only tells whether an owner exists; -Reset removes the password, the authenticator,
# the recovery codes and every session; -ClearRecipient (with -Reset) also removes the notification recipient. It never prints a
# password or a secret. A confirmed reset also sets the rights of the setup folder (<DataRoot>\setup) back to the base of the
# installation (SYSTEM and Administrators full, the API account modify) plus read for one person: -SetupReaderSid, or else the account
# that runs this script. Every earlier read grant is dropped, so only that person can open the new setup with the code from the Start
# menu; another user of the PC asks once for administrator rights again (Open-Distill.ps1).
#
# Example (elevated):
#   .\Reset-DistillOwner.ps1                         # does an owner exist?
#   .\Reset-DistillOwner.ps1 -Reset                  # reset, then open Distill from the Start menu and set it up again
#   .\Reset-DistillOwner.ps1 -Reset -ClearRecipient  # also remove the notification recipient
#   .\Reset-DistillOwner.ps1 -Reset -SetupReaderSid S-1-5-21-...  # the new setup is for this user account
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [switch]$Reset,
    [switch]$ClearRecipient,
    [string]$SetupReaderSid = ''
)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$ResetSwitch = '--reset-owner'
$ConfirmSwitch = '--confirm'
$ClearRecipientSwitch = '--clear-recipient'

if (-not (Test-DistillAdministrator)) { throw 'Run this script in a PowerShell started as administrator.' }
if ($ClearRecipient -and -not $Reset) { throw '-ClearRecipient only works together with -Reset.' }
if ($SetupReaderSid -and -not $Reset) { throw '-SetupReaderSid only works together with -Reset.' }
if ($SetupReaderSid) {
    if (-not (Test-DistillUserAccount $SetupReaderSid)) { throw "-SetupReaderSid '$SetupReaderSid' is not the SID of a user account. Nothing was changed." }
}
else {
    $runningSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    if (Test-DistillUserAccount $runningSid) { $SetupReaderSid = $runningSid }
}
$setupReaders = @()
if ($SetupReaderSid) { $setupReaders = @($SetupReaderSid) }
$layout = Get-DistillLayout
if ($Reset) { Assert-DistillSafeFolder $layout.Setup }

$executable = Join-Path $layout.Current $DistillApiExecutable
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
    Write-DistillStep "Setting the rights of $($layout.Setup) back (read only for the new owner's account)"
    Set-DistillSetupFolderAccess $layout.Setup (Get-DistillServiceSid $DistillApiServiceName) $setupReaders
    $service.Start()
    Write-Host "Open Distill from the Start menu (or run Open-Distill.ps1 from $PSScriptRoot in a PowerShell window that is NOT run as administrator): the setup opens with a new setup code." -ForegroundColor Green
}
