# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Opens Auditus on this PC (spec section 6): the launcher behind the Start menu entry "Auditus" and the last page of the setup, run as
# the signed-in user, never elevated. It waits until Auditus answers on /health and checks that every listener on port 5080 is the process
# of the service CogiArtAuditus (another program that took the port first never gets the code: no code is read, no browser opens), then
# asks the anonymous session state (GET /api/session). While the first setup is open and needs the one-time setup code it reads the code file
# (<DataRoot>\setup\setup-code.txt; the state is read first, so the API has already replaced a code older than its maximum age) and
# opens /setup#code=<code>, the same link format as the setup link of a server. When this user may not read the file, it starts the
# installed copy of itself once elevated with -GrantSetupRead <this user's SID> (one Windows prompt); that instance only adds a read
# entry for this account to the setup folder and ends, it never starts a browser. A refused prompt opens /setup without a code (the page
# then says to open Auditus from the Start menu). Once the setup is done it opens the start page, without a prompt and without
# touching the file. The page opens in Microsoft Edge as an app window (msedge --app=<url>, Edge found through its App Paths entry),
# otherwise in the default browser. The code stays on the Edge command line as long as that Edge window runs; other standard users
# cannot read another user's process command line (accepted risk, spec section 6). Started elevated anyway (UAC off, an administrator
# console), it never starts a browser itself: it hands the address to explorer.exe, which opens it in the default browser of the
# desktop of the signed-in user (not elevated while UAC is on; with UAC off every program of that user runs with full rights anyway),
# without the app window.
#
#   .\Open-Auditus.ps1                                  # open Auditus
#   .\Open-Auditus.ps1 -PrintUrlOnly                    # print the address instead of opening a browser (CI); never prompts, also
#                                                       # elevated (the port check still applies)
#   .\Open-Auditus.ps1 -GrantSetupRead S-1-5-21-...     # elevated only: give this account read access to the setup folder
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [switch]$PrintUrlOnly,
    [string]$GrantSetupRead = '',
    [int]$HealthTimeoutSeconds = 120
)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')

$HealthPollSeconds = 2
$RequestTimeoutSeconds = 5
$ExitSuccess = 0
$ExitFailed = 1
$EdgeAppPathKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe'
$EdgeAppSwitch = '--app='
$MessageTitle = 'Auditus'

function Test-AuditusAnswers {
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusHealthUrl) -TimeoutSec $RequestTimeoutSeconds
        return ($response.StatusCode -eq 200)
    }
    catch { return $false }
}

function Wait-AuditusAnswers([int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-AuditusAnswers) { return $true }
        Start-Sleep -Seconds $HealthPollSeconds
    }
    return $false
}

# The session state as an object (state, setupCodeRequired, ...), or $null when Auditus gives no readable answer.
function Get-AuditusSessionState {
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusSessionUrl) -TimeoutSec $RequestTimeoutSeconds
        $content = $response.Content
        # Windows PowerShell 5.1 hands an answer it does not take for text over as bytes.
        if ($content -is [byte[]]) { $content = [System.Text.Encoding]::UTF8.GetString($content) }
        return ($content | ConvertFrom-Json)
    }
    catch { return $null }
}

function Test-AccessDenied([System.Exception]$Exception) {
    for ($current = $Exception; $current; $current = $current.InnerException) {
        if ($current -is [System.UnauthorizedAccessException]) { return $true }
    }
    return $false
}

# The code from the file as { Code; Denied }: Denied is true when this account may not read it (then a grant can help), the code is
# empty when the file is missing, unreadable or damaged.
function Read-SetupCode([string]$Path) {
    try {
        return [pscustomobject]@{ Code = [System.IO.File]::ReadAllText($Path).Trim(); Denied = $false }
    }
    catch {
        return [pscustomobject]@{ Code = ''; Denied = (Test-AccessDenied $_.Exception) }
    }
}

# Asks Windows once to run the installed launcher elevated with -GrantSetupRead for this account; true when that instance succeeded.
# Only the copy in the program folder is started elevated (only administrators can change it), never a copy elsewhere.
function Request-SetupReadAccess([string]$Sid) {
    $installed = Join-Path (Get-AuditusLayout).Scripts $AuditusLauncherScriptName
    if (-not (Test-Path -LiteralPath $installed)) { return $false }
    $arguments = ConvertTo-AuditusRelaunchArguments $installed @{ GrantSetupRead = $Sid }
    try {
        $elevated = Start-Process -FilePath (Get-AuditusWindowsPowerShell) -ArgumentList $arguments `
            -Verb RunAs -WindowStyle Hidden -Wait -PassThru
        return ($elevated.ExitCode -eq $ExitSuccess)
    }
    catch {
        return $false
    }
}

# Elevated, the launcher never starts a browser itself (a browser with administrator rights): explorer.exe opens the address in the
# default browser of the user's desktop instead.
function Start-AuditusBrowser([string]$Url, [bool]$Elevated) {
    if ($Elevated) {
        Start-Process -FilePath (Join-Path ([Environment]::GetFolderPath('Windows')) 'explorer.exe') -ArgumentList ('"' + $Url + '"')
        return
    }
    $edge = (Get-ItemProperty -Path $EdgeAppPathKey -ErrorAction SilentlyContinue).'(default)'
    if ($edge -and (Test-Path -LiteralPath $edge)) {
        Start-Process -FilePath $edge -ArgumentList ($EdgeAppSwitch + $Url)
        return
    }
    Start-Process $Url
}

function Show-AuditusProblem([string]$Text) {
    if ($PrintUrlOnly) {
        [Console]::Error.WriteLine($Text)
        return
    }
    Add-Type -AssemblyName System.Windows.Forms
    [void][System.Windows.Forms.MessageBox]::Show($Text, $MessageTitle, 'OK', 'Warning')
}

# --- Elevated grant: only adds the read entry, never opens anything ---------------------------------------------------------
if ($GrantSetupRead) {
    if (-not (Test-AuditusUserAccount $GrantSetupRead)) { [Console]::Error.WriteLine('-GrantSetupRead needs the SID of a user account.'); exit $ExitFailed }
    if (-not (Test-AuditusAdministrator)) { [Console]::Error.WriteLine('-GrantSetupRead needs administrator rights.'); exit $ExitFailed }
    try {
        $setupFolder = (Get-AuditusLayout).Setup
        if (-not (Test-Path -LiteralPath $setupFolder)) { throw "$setupFolder is missing; run the installation again." }
        Assert-AuditusSafeFolder $setupFolder
        Add-AuditusReadAccess $setupFolder $GrantSetupRead
        exit $ExitSuccess
    }
    catch {
        [Console]::Error.WriteLine($_.Exception.Message)
        exit $ExitFailed
    }
}

# --- Open Auditus -----------------------------------------------------------------------------------------------------------
$elevated = Test-AuditusAdministrator
$diagnostics = Join-Path (Get-AuditusLayout).Scripts $AuditusDiagnosticsScriptName
if (-not (Wait-AuditusAnswers $HealthTimeoutSeconds)) {
    Show-AuditusProblem ("Auditus does not answer on $(Get-AuditusBaseUrl)/ yet. Wait a moment and open it again from the Start menu. " +
        "If it keeps happening, an administrator can run $diagnostics, which writes a report to the desktop.")
    exit $ExitFailed
}
if (-not (Test-AuditusPortHeldByService $AuditusHttpPort $AuditusApiServiceName)) {
    Show-AuditusProblem ("Another program answers on $(Get-AuditusBaseUrl)/, not the Auditus service, so Auditus was not opened. " +
        "Restart the PC and open Auditus again from the Start menu. If it keeps happening, an administrator can run $diagnostics, " +
        "which writes a report to the desktop.")
    exit $ExitFailed
}

$state = Get-AuditusSessionState
$setupOpen = $state -and $state.state -eq $AuditusSetupOpenState
$code = ''
if ($setupOpen -and $state.setupCodeRequired) {
    $codeFile = (Get-AuditusLayout).SetupCode
    $read = Read-SetupCode $codeFile
    $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    if ($read.Denied -and -not $PrintUrlOnly -and -not $elevated -and (Test-AuditusUserSid $sid)) {
        [void](Request-SetupReadAccess $sid)
        $read = Read-SetupCode $codeFile
    }
    $code = $read.Code
}

$url = Get-AuditusLaunchUrl ([bool]$setupOpen) $code
if ($PrintUrlOnly) {
    Write-Output $url
    exit $ExitSuccess
}
Start-AuditusBrowser $url $elevated
exit $ExitSuccess
