# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Removes a Distill installation made by Install-Distill.ps1 (spec section 12): stops and deletes the services KlacksDistillUpdater
# (when present), KlacksDistill, KlacksDistillStt and KlacksDistillPostgres, ends leftover processes that run from the program folder
# (by path only, so Klacks and its own Klacks.Stt on the same PC are never touched), deletes the event log sources Klacks.Distill.Api
# and Klacks.Distill.Updater (Klacks.Stt stays, Klacks uses it too) and the program folder. The data folder (database, secrets,
# key ring certificate and keys, helpers, speech models, backups) is kept unless -RemoveData is given, so a later installation takes
# it over; the key ring and its certificate always stay or go together with the database. .NET and the Visual C++ runtime stay.
# Exit code 0 = removed, 1 = something could not be removed (details in the console or -LogPath). It can be run again after a partial
# failure: services and folders that are already gone are skipped. Folders are deleted with rd, which removes a link below them as a
# link and never enters its target (the junction "current", or one a service account made in a folder it may change).
# Modelled on Klacks.Api deploy/native/windows/Uninstall-Klacks.ps1.
#
# Example (elevated):
#   .\Uninstall-Distill.ps1                                  # keep C:\ProgramData\KlacksDistill
#   .\Uninstall-Distill.ps1 -RemoveData                      # also delete the database, the secrets and the key ring
#   .\Uninstall-Distill.ps1 -LogPath C:\Temp\uninstall.txt   # also write the output to a report file
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [switch]$RemoveData,
    [string]$LogPath
)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$ProcessExitTimeoutSeconds = 60
$RemoveAttempts = 10
$RemoveRetryDelaySeconds = 3
$ScExitCodeSuccess = 0
$ScExitCodeServiceDoesNotExist = 1060
$ScExitCodeServiceMarkedForDelete = 1072
$ExitCodeSuccess = 0
$ExitCodeFailed = 1
$RemovedEventSources = @($DistillApiEventSource, $DistillUpdaterEventSource)

function Remove-DistillService([string]$Name) {
    $service = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if (-not $service) { return }
    if ($service.Status -ne 'Stopped') {
        Write-DistillStep "Stopping service $Name"
        Stop-Service -Name $Name -Force -ErrorAction SilentlyContinue
        try { $service.WaitForStatus('Stopped', $DistillServiceStopTimeout) } catch { Write-Warning "Service $Name did not stop in time." }
    }
    Write-DistillStep "Removing service $Name"
    sc.exe delete $Name | Out-Null
    $exitCode = $LASTEXITCODE
    switch ($exitCode) {
        $ScExitCodeSuccess { }
        $ScExitCodeServiceDoesNotExist { }
        $ScExitCodeServiceMarkedForDelete { Write-Warning "Service $Name is already marked for deletion; Windows removes it once its process has ended." }
        default { throw "Could not remove the service $Name (sc.exe delete exited with $exitCode)." }
    }
}

# Only processes whose program file lies below the program folder: Klacks.Stt.exe of a Klacks installation has the same name.
function Stop-DistillProcesses([string]$Root) {
    $prefix = $Root.TrimEnd([char]92) + [char]92
    $running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object {
        $path = $null
        try { $path = $_.Path } catch { }
        $path -and $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
    })
    if ($running.Count -eq 0) { return }
    Write-DistillStep "Ending remaining Distill processes ($((@($running | ForEach-Object { $_.ProcessName }) | Sort-Object -Unique) -join ', '))"
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    $running | Wait-Process -Timeout $ProcessExitTimeoutSeconds -ErrorAction SilentlyContinue
}

$transcribing = $false
if ($LogPath) {
    try {
        Start-Transcript -LiteralPath $LogPath -Force | Out-Null
        $transcribing = $true
    }
    catch {
        Write-Warning "Could not write the report ${LogPath}: $($_.Exception.Message)"
    }
}

$exitCode = $ExitCodeSuccess
try {
    if (-not (Test-DistillAdministrator)) { throw 'Run this script in a PowerShell started as administrator.' }
    $programRoot = Get-DistillProgramRoot
    $dataRoot = Get-DistillDataRoot

    foreach ($name in $DistillServiceNames) { Remove-DistillService $name }
    Stop-DistillProcesses $programRoot

    foreach ($source in $RemovedEventSources) {
        if ([System.Diagnostics.EventLog]::SourceExists($source)) {
            Write-DistillStep "Removing event log source $source"
            [System.Diagnostics.EventLog]::DeleteEventSource($source)
        }
    }

    if (Test-Path -LiteralPath $programRoot) {
        Write-DistillStep "Deleting $programRoot"
        Remove-DistillTree $programRoot $RemoveAttempts $RemoveRetryDelaySeconds
    }

    if ($RemoveData) {
        if (Test-Path -LiteralPath $dataRoot) {
            Write-DistillStep "Deleting $dataRoot (database, secrets, key ring, speech models, backups)"
            Remove-DistillTree $dataRoot $RemoveAttempts $RemoveRetryDelaySeconds
        }
    }
    elseif (Test-Path -LiteralPath $dataRoot) {
        Write-Host "Data kept in $dataRoot; a new installation takes it over. Delete it with -RemoveData if you no longer need it." -ForegroundColor Yellow
    }

    Write-Host 'Distill has been removed.' -ForegroundColor Green
}
catch {
    $exitCode = $ExitCodeFailed
    Write-Host "UNINSTALLATION FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host $_.ScriptStackTrace
}
finally {
    if ($transcribing) { Stop-Transcript | Out-Null }
}

exit $exitCode
