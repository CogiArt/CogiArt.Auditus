# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (installer legs without .NET): hides every installed version of Microsoft.NETCore.App and Microsoft.AspNetCore.App of the
# pinned major version by moving their folders out of <dotnet root>\shared into -HiddenDirectory (a renamed folder would still count:
# the detection reads the part before a hyphen as the version). Before that it prints what the runner has (dotnet --list-runtimes
# and the .NET entries of the installed apps): when the pinned version is already registered with Windows, the Microsoft installer may
# see nothing to do and the setup has to repair. Afterwards both frameworks must be missing for the pin of runtime.json.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PinPath,
    [Parameter(Mandatory = $true)][string]$HiddenDirectory
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'AuditusInstallCommon.ps1')

$UninstallRoots = @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*')
$RuntimeEntryPattern = 'Microsoft (\.NET|ASP\.NET Core).*Runtime'

$pin = Get-Content -Raw -LiteralPath $PinPath | ConvertFrom-Json
$minimum = ConvertTo-AuditusRuntimeVersion $pin.version
$root = Get-AuditusDotnetRoot $pin.rid
Write-Host "Pin $($pin.version) for $($pin.rid); .NET root $root"
$dotnet = Join-Path $root 'dotnet.exe'
if (Test-Path -LiteralPath $dotnet) { & $dotnet --list-runtimes }
Get-ItemProperty -Path $UninstallRoots -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -match $RuntimeEntryPattern } |
    ForEach-Object { "installed app: $($_.DisplayName)" } | Sort-Object -Unique

foreach ($framework in $AuditusRequiredFrameworks) {
    $folder = Join-Path $root "shared\$framework"
    if (-not (Test-Path -LiteralPath $folder)) { continue }
    foreach ($directory in @(Get-ChildItem -LiteralPath $folder -Directory)) {
        $version = ConvertTo-AuditusRuntimeVersion $directory.Name
        if (-not $version -or $version.Major -ne $minimum.Major) { continue }
        $target = Join-Path (Join-Path $HiddenDirectory $framework) $directory.Name
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Move-Item -LiteralPath $directory.FullName -Destination $target
        Write-Host "Hidden: $framework $($directory.Name)"
    }
}

$missing = Get-AuditusMissingRuntimes $root (New-AuditusRuntimeMinimums $pin.version)
foreach ($framework in $AuditusRequiredFrameworks) {
    if (-not $missing.ContainsKey($framework)) { throw "$framework $($pin.version) or newer is still found in $root." }
}
Write-Host 'Both frameworks are missing for the pin; the setup has to install them.'
