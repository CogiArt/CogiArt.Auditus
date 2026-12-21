# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (installer legs without .NET, after the setup): both frameworks of the pin are present again, the setup log shows that the
# Microsoft installers ran (their exit codes) and what the setup found out (whether the ASP.NET Core Runtime installer brought
# Microsoft.NETCore.App). The lines are printed for the report of the gate.
# -ExpectNothingInstalled (installer legs that keep the runner's .NET, which meets the minimum of RELEASE): the setup checked the
# runtime, found nothing missing and neither downloaded nor ran a Microsoft installer.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PinPath,
    [Parameter(Mandatory = $true)][string]$SetupLogPath,
    [switch]$ExpectNothingInstalled
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'AuditusInstallCommon.ps1')

$InstallerRunPattern = ' /(install|repair) exited with|could not be started|Runtime download'

$pin = Get-Content -Raw -LiteralPath $PinPath | ConvertFrom-Json
$root = Get-AuditusDotnetRoot $pin.rid

$lines = @(Select-String -LiteralPath $SetupLogPath -Pattern 'Runtime check|exited with|could not be started|Finding:|still missing|after .*: (present|missing)' | ForEach-Object { $_.Line })
$lines | ForEach-Object { Write-Host $_ }
if ($ExpectNothingInstalled) {
    if (-not ($lines | Where-Object { $_ -match 'Runtime check in ' })) { throw 'The setup log shows no runtime check.' }
    $runs = @(Select-String -LiteralPath $SetupLogPath -Pattern $InstallerRunPattern | ForEach-Object { $_.Line })
    if ($runs.Count -gt 0) { throw "The runtime of the runner meets RELEASE, yet the setup downloaded or ran an installer: $($runs -join ' / ')" }
    Write-Host 'The runtime met the minimum of RELEASE; the setup downloaded and installed nothing.'
    exit 0
}
$missing = Get-AuditusMissingRuntimes $root (New-AuditusRuntimeMinimums $pin.version)
if ($missing.Count -gt 0) { throw "Still missing after the setup: $(@($missing.Keys) -join ', ')." }
if (-not ($lines | Where-Object { $_ -match "$([regex]::Escape($pin.installers[0].file)) /install exited with" })) {
    throw 'The setup log shows no run of the ASP.NET Core Runtime installer.'
}
foreach ($framework in $AuditusRequiredFrameworks) {
    Get-ChildItem -LiteralPath (Join-Path $root "shared\$framework") -Directory | ForEach-Object { Write-Host "now installed: $framework $($_.Name)" }
}
Write-Host 'The setup installed the .NET runtime it needed.'
