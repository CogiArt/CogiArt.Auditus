# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Helpers of start-auditus.ps1 for the optional local speech recognition (Klacks.Stt). Dot-source it; do not run it.
#
# Rule: Klacks.Stt is optional. Nothing here ever stops Auditus from starting: a missing installation prints nothing, every
# other problem prints one plain German line, and the functions never throw. Start-AuditusStt starts the program only when it is
# installed under <SttFolder>\app and nothing answers yet at its health address. The two settings Stt needs (model folder and
# address) are handed to the child process only (Start-Process -Environment); the environment of the calling script stays untouched.
# Stop-AuditusStt stops only a process that this script started AND whose program file lies under the app folder. A start that does not
# become ready (timeout, early exit, Ctrl+C during the wait) stops the process it started before it ends.

$script:AuditusSttDefaultFolder = Join-Path $env:USERPROFILE '.klacks\stt'
$script:AuditusSttAppSubfolder = 'app'
$script:AuditusSttModelsSubfolder = 'models'
$script:AuditusSttExeName = 'Klacks.Stt.exe'
$script:AuditusSttAddress = 'http://127.0.0.1:5095'
$script:AuditusSttHealthPath = '/health'
$script:AuditusSttModelDirectoryVariable = 'Stt__ModelDirectory'
$script:AuditusSttUrlsVariable = 'ASPNETCORE_URLS'
$script:AuditusSttStartTimeoutSeconds = 30
$script:AuditusSttProbeTimeoutSeconds = 2
$script:AuditusSttPollMilliseconds = 500

function Test-AuditusSttHealthy {
    param([string]$Address = $script:AuditusSttAddress)
    try {
        $response = Invoke-WebRequest -Uri "$($Address.TrimEnd('/'))$($script:AuditusSttHealthPath)" -TimeoutSec $script:AuditusSttProbeTimeoutSeconds -SkipHttpErrorCheck -NoProxy
        return $response.StatusCode -eq 200
    }
    catch {
        return $false
    }
}

function Test-AuditusSttProcessInFolder {
    param($Process, [string]$AppFolder)
    try {
        $processPath = [System.IO.Path]::GetFullPath($Process.Path)
        $folderPath = [System.IO.Path]::GetFullPath($AppFolder).TrimEnd('\') + '\'
        return $processPath.StartsWith($folderPath, [System.StringComparison]::OrdinalIgnoreCase)
    }
    catch {
        return $false
    }
}

function Stop-AuditusStt {
    param($Process, [string]$AppFolder, [switch]$Quiet)
    if ($null -eq $Process) { return }
    try {
        $Process.Refresh()
        if ($Process.HasExited) { return }
        if (-not (Test-AuditusSttProcessInFolder -Process $Process -AppFolder $AppFolder)) { return }
        Stop-Process -Id $Process.Id -Force -ErrorAction Stop
        if (-not $Quiet) { Write-Host 'Spracherkennung (Klacks.Stt): beendet.' }
    }
    catch {
        Write-Host 'Spracherkennung (Klacks.Stt): konnte nicht beendet werden. Beende den Prozess Klacks.Stt bei Bedarf im Task-Manager.' -ForegroundColor Yellow
    }
}

function Start-AuditusStt {
    param(
        [string]$SttFolder = $script:AuditusSttDefaultFolder,
        [string]$Address = $script:AuditusSttAddress,
        [int]$TimeoutSeconds = $script:AuditusSttStartTimeoutSeconds
    )
    try {
        $appFolder = Join-Path $SttFolder $script:AuditusSttAppSubfolder
        $exePath = Join-Path $appFolder $script:AuditusSttExeName
        if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { return $null }
        if (Test-AuditusSttHealthy -Address $Address) {
            Write-Host "Spracherkennung (Klacks.Stt): läuft schon unter $Address."
            return $null
        }

        $environment = @{
            $script:AuditusSttModelDirectoryVariable = (Join-Path $SttFolder $script:AuditusSttModelsSubfolder)
            $script:AuditusSttUrlsVariable           = $Address
        }
        $process = Start-Process -FilePath $exePath -WorkingDirectory $appFolder -WindowStyle Hidden -PassThru -Environment $environment
        $ready = $false
        try {
            $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
            while ([DateTime]::UtcNow -lt $deadline) {
                if ($process.HasExited) { break }
                if (Test-AuditusSttHealthy -Address $Address) {
                    $ready = $true
                    Write-Host "Spracherkennung (Klacks.Stt): gestartet, bereit unter $Address."
                    return $process
                }
                Start-Sleep -Milliseconds $script:AuditusSttPollMilliseconds
            }
        }
        finally {
            if (-not $ready) { Stop-AuditusStt -Process $process -AppFolder $appFolder -Quiet }
        }
        Write-Host 'Spracherkennung (Klacks.Stt): liess sich nicht starten. Auditus startet trotzdem; die Spracheingabe geht dann nicht.' -ForegroundColor Yellow
        return $null
    }
    catch {
        Write-Host 'Spracherkennung (Klacks.Stt): liess sich nicht starten. Auditus startet trotzdem; die Spracheingabe geht dann nicht.' -ForegroundColor Yellow
        return $null
    }
}
