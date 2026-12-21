# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Writes a diagnostics report of an Auditus installation on this PC: Windows and processor, the installed version (RELEASE), the
# .NET runtimes and the Visual C++ runtime, the four services (state, start type, account, process), who listens on the ports 5080,
# 5095 and the PostgreSQL port, the answer of /health, the rights of the data folders (by SID and name), the names (never the content)
# of the secret files and the last warnings and errors of the event log sources CogiArt.Auditus.Api and Klacks.Stt. It changes nothing
# and prints no secret. Run it elevated for the complete picture (the data folders are closed to other users). Modelled on Klacks.Api
# deploy/native/windows/Get-KlacksDiagnostics.ps1.
#
# Example: .\Get-AuditusDiagnostics.ps1 -OutputPath C:\Temp\auditus-diagnostics.txt   (default: a file on the desktop)
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Continue'
. (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')

$EventCount = 20
$HealthTimeoutSeconds = 10
$EventLevels = @(1, 2, 3)

if (-not $OutputPath) {
    $OutputPath = Join-Path ([Environment]::GetFolderPath('Desktop')) "Auditus-Diagnostics-$(Get-Date -Format 'yyyyMMdd-HHmmss').txt"
}
$layout = Get-AuditusLayout
$programRoot = $layout.ProgramRoot
$dataRoot = $layout.DataRoot
$lines = New-Object System.Collections.Generic.List[string]

function Add-Section([string]$Title) { $lines.Add(''); $lines.Add("== $Title") }

function Add-Line([string]$Text) { $lines.Add($Text) }

function Add-Safely([string]$Title, [scriptblock]$Block) {
    Add-Section $Title
    try { & $Block } catch { Add-Line "unavailable: $($_.Exception.Message)" }
}

function Get-AccountName([System.Security.Principal.IdentityReference]$Sid) {
    try { return $Sid.Translate([System.Security.Principal.NTAccount]).Value } catch { return '?' }
}

Add-Line "Auditus diagnostics $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')"
Add-Line "Administrator: $(Test-AuditusAdministrator)"

Add-Safely 'Windows' {
    $os = Get-CimInstance Win32_OperatingSystem
    Add-Line "$($os.Caption) $($os.Version) build $($os.BuildNumber), language $((Get-Culture).Name), time zone $((Get-TimeZone).Id)"
    Add-Line "Processor: $(Get-AuditusProcessorRid); PowerShell $($PSVersionTable.PSVersion)"
}

Add-Safely 'Installed version' {
    $release = Join-Path $layout.Current $AuditusReleaseFileName
    if (Test-Path -LiteralPath $release) { Get-Content -LiteralPath $release | ForEach-Object { Add-Line $_ } } else { Add-Line "no $release" }
    $versions = $layout.Versions
    if (Test-Path -LiteralPath $versions) { Add-Line "versions: $((Get-ChildItem -LiteralPath $versions -Directory | ForEach-Object { $_.Name }) -join ', ')" }
}

Add-Safely 'Runtimes' {
    foreach ($rid in $AuditusSupportedRids) {
        $root = Get-AuditusDotnetRoot $rid
        foreach ($framework in $AuditusRequiredFrameworks) {
            $folder = Join-Path $root "shared\$framework"
            $found = 'none'
            if (Test-Path -LiteralPath $folder) { $found = (Get-ChildItem -LiteralPath $folder -Directory | ForEach-Object { $_.Name }) -join ', ' }
            Add-Line "$rid $root $framework`: $found"
        }
        Add-Line "$rid Visual C++ runtime: $(Test-AuditusVcRuntime $rid)"
    }
}

Add-Safely 'Services' {
    foreach ($name in $AuditusServiceNames) {
        $service = Get-CimInstance Win32_Service -Filter "Name='$name'"
        if ($service) {
            Add-Line "$name`: $($service.State), $($service.StartMode), account $($service.StartName), process $($service.ProcessId), $($service.PathName)"
        }
        else {
            Add-Line "$name`: not registered"
        }
    }
}

Add-Safely 'Ports' {
    $postgresPort = Get-AuditusClusterPort $layout.PgData
    foreach ($port in @($AuditusHttpPort, $AuditusSttPort, $postgresPort)) {
        if (-not $port) { continue }
        $owner = Get-AuditusPortOwner $port
        if ($owner) { Add-Line "$port`: $($owner.Name) (process $($owner.Id)) $($owner.Path)" } else { Add-Line "$port`: nobody listens" }
    }
}

Add-Safely 'Health' {
    $url = Get-AuditusHealthUrl
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusHealthUrl) -TimeoutSec $HealthTimeoutSeconds
        Add-Line "$url -> $($response.StatusCode) $($response.Content)"
    }
    catch {
        Add-Line "$url -> $($_.Exception.Message)"
    }
}

Add-Safely 'Data folder rights' {
    if (-not (Test-Path -LiteralPath $dataRoot)) { Add-Line "no $dataRoot"; return }
    $folders = @(Get-Item -LiteralPath $dataRoot) + @(Get-ChildItem -LiteralPath $dataRoot -Directory)
    $folders += @(Get-Item -LiteralPath $layout.Secrets -ErrorAction SilentlyContinue)
    foreach ($folder in $folders) {
        $acl = Get-Acl -LiteralPath $folder.FullName
        $rules = $acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]) | ForEach-Object {
            "$($_.IdentityReference.Value) ($(Get-AccountName $_.IdentityReference)) $($_.AccessControlType) $($_.FileSystemRights) $($_.InheritanceFlags)"
        }
        Add-Line "$($folder.FullName) protected=$($acl.AreAccessRulesProtected)"
        foreach ($rule in $rules) { Add-Line "    $rule" }
    }
    $secrets = $layout.Secrets
    if (Test-Path -LiteralPath $secrets) { Add-Line "secret files: $((Get-ChildItem -LiteralPath $secrets -File | ForEach-Object { $_.Name }) -join ', ')" }
    Add-Line "key ring certificate: $(Test-Path -LiteralPath $layout.Certificate)"
    $keyRing = $layout.KeyRing
    if (Test-Path -LiteralPath $keyRing) { Add-Line "key ring keys: $(@(Get-ChildItem -LiteralPath $keyRing -Filter 'key-*.xml' -File).Count)" }
}

Add-Safely 'PostgreSQL' {
    $pgData = $layout.PgData
    Add-Line "cluster major: $(Get-AuditusClusterMajor $pgData); port: $(Get-AuditusClusterPort $pgData)"
    $bin = $layout.PostgresBin
    if (Test-Path -LiteralPath $bin) { Add-Line "binaries major: $(Get-AuditusPostgresBinaryMajor $bin)" }
}

Add-Safely 'Event log' {
    foreach ($source in @($AuditusApiEventSource, $AuditusSttEventSource)) {
        if (-not [System.Diagnostics.EventLog]::SourceExists($source)) { Add-Line "$source`: source not registered"; continue }
        $events = Get-WinEvent -FilterHashtable @{ LogName = $AuditusEventLogName; ProviderName = $source; Level = $EventLevels } -MaxEvents $EventCount -ErrorAction SilentlyContinue
        if (-not $events) { Add-Line "$source`: no warnings or errors"; continue }
        foreach ($entry in $events) {
            $message = "$($entry.Message)".Replace("`r", ' ').Replace("`n", ' ')
            Add-Line "$source $($entry.TimeCreated.ToString('s')) $($entry.LevelDisplayName): $message"
        }
    }
}

[System.IO.File]::WriteAllLines($OutputPath, $lines.ToArray(), (New-Object System.Text.UTF8Encoding $false))
Write-Host "Diagnostics written to $OutputPath" -ForegroundColor Green
