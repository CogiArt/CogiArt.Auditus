# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Resets the way into Auditus on this PC (spec section 6.4), the Windows counterpart of deploy/auditus-reset-owner: runs
# CogiArt.Auditus.Api.exe --reset-owner (OwnerResetCommandLine) with the environment of the service CogiArtAuditus, so it reads the
# same database and secrets, and restarts the service after a confirmed reset. Administrator rights are the proof of ownership (they
# can read the secrets folder). Without -Reset it only tells whether an owner exists; -Reset removes the password, the authenticator,
# the recovery codes and every session; -ClearRecipient (with -Reset) also removes the notification recipient. It never prints a
# password or a secret. While another app handles the sign-in of this installation the program keeps the owner and ends only the accesses
# (password and authenticator are reset in that app). A confirmed reset also sets the rights of the setup folder (<DataRoot>\setup) back to the base of the
# installation (SYSTEM and Administrators full, the API account modify) plus read for one person: -SetupReaderSid, or else the account
# that runs this script. Every earlier read grant is dropped, so only that person can open the new setup with the code from the Start
# menu; another user of the PC asks once for administrator rights again (Open-Auditus.ps1).
#
# Example (elevated):
#   .\Reset-AuditusOwner.ps1                         # does an owner exist?
#   .\Reset-AuditusOwner.ps1 -Reset                  # reset, then open Auditus from the Start menu and set it up again
#   .\Reset-AuditusOwner.ps1 -Reset -ClearRecipient  # also remove the notification recipient
#   .\Reset-AuditusOwner.ps1 -Reset -SetupReaderSid S-1-5-21-...  # the new setup is for this user account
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
. (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')

$ResetSwitch = '--reset-owner'
$ConfirmSwitch = '--confirm'
$ClearRecipientSwitch = '--clear-recipient'
$ResetDoneLine = 'owner-reset=done'

if (-not (Test-AuditusAdministrator)) { throw 'Run this script in a PowerShell started as administrator.' }
if ($ClearRecipient -and -not $Reset) { throw '-ClearRecipient only works together with -Reset.' }
if ($SetupReaderSid -and -not $Reset) { throw '-SetupReaderSid only works together with -Reset.' }
if ($SetupReaderSid) {
    if (-not (Test-AuditusUserAccount $SetupReaderSid)) { throw "-SetupReaderSid '$SetupReaderSid' is not the SID of a user account. Nothing was changed." }
}
else {
    $runningSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    if (Test-AuditusUserAccount $runningSid) { $SetupReaderSid = $runningSid }
}
$setupReaders = @()
if ($SetupReaderSid) { $setupReaders = @($SetupReaderSid) }
$layout = Get-AuditusLayout
if ($Reset) { Assert-AuditusSafeFolder $layout.Setup }

$executable = Join-Path $layout.Current $AuditusApiExecutable
if (-not (Test-Path -LiteralPath $executable)) { throw "Auditus is not installed ($executable is missing)." }
$serviceKey = "HKLM:\SYSTEM\CurrentControlSet\Services\$AuditusApiServiceName"
$environment = (Get-ItemProperty -Path $serviceKey -Name 'Environment' -ErrorAction SilentlyContinue).Environment
if (-not $environment) { throw "The service $AuditusApiServiceName has no settings; run the installation again." }

$arguments = @($ResetSwitch)
if ($Reset) { $arguments += $ConfirmSwitch }
if ($ClearRecipient) { $arguments += $ClearRecipientSwitch }

$startInfo = New-Object System.Diagnostics.ProcessStartInfo $executable
$startInfo.Arguments = $arguments -join ' '
$startInfo.UseShellExecute = $false
$startInfo.RedirectStandardOutput = $true
$startInfo.WorkingDirectory = Split-Path -Parent $executable
foreach ($entry in $environment) {
    $pair = $entry.Split('=', 2)
    $startInfo.EnvironmentVariables[$pair[0]] = $pair[1]
}
$process = [System.Diagnostics.Process]::Start($startInfo)
$output = $process.StandardOutput.ReadToEnd().TrimEnd()
$process.WaitForExit()
if ($output) { Write-Host $output }
if ($process.ExitCode -ne 0) { throw "The reset failed (exit code $($process.ExitCode)); nothing was restarted." }
if ($Reset -and (($output -split "`r?`n") | Select-Object -Last 1) -cne $ResetDoneLine) {
    throw "The reset did not report success (last line $ResetDoneLine expected); nothing was restarted."
}

if ($Reset) {
    $service = Get-Service -Name $AuditusApiServiceName
    if ($service.Status -ne 'Stopped') {
        Write-DistillStep "Restarting service $AuditusApiServiceName"
        Stop-Service -Name $AuditusApiServiceName -Force
        $service.WaitForStatus('Stopped', $AuditusServiceStopTimeout)
    }
    Write-DistillStep "Setting the rights of $($layout.Setup) back (read only for the new owner's account)"
    Set-AuditusSetupFolderAccess $layout.Setup (Get-AuditusServiceSid $AuditusApiServiceName) $setupReaders
    $service.Start()
    Write-Host "Open Auditus from the Start menu (or run Open-Auditus.ps1 from $PSScriptRoot in a PowerShell window that is NOT run as administrator): where the reset removed the owner, the setup opens with a new setup code." -ForegroundColor Green
}
