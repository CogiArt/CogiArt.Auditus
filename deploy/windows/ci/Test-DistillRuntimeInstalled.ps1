# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (installer legs without .NET, after the setup): both frameworks of the pin are present again, the setup log shows that the
# Microsoft installers ran (their exit codes) and what the setup found out (whether the ASP.NET Core Runtime installer brought
# Microsoft.NETCore.App). The lines are printed for the report of the gate.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PinPath,
    [Parameter(Mandatory = $true)][string]$SetupLogPath
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

$pin = Get-Content -Raw -LiteralPath $PinPath | ConvertFrom-Json
$root = Get-DistillDotnetRoot $pin.rid
$minimums = @{}
foreach ($framework in $DistillRequiredFrameworks) { $minimums[$framework] = $pin.version }
$missing = Get-DistillMissingRuntimes $root $minimums
if ($missing.Count -gt 0) { throw "Still missing after the setup: $(@($missing.Keys) -join ', ')." }

$lines = @(Select-String -LiteralPath $SetupLogPath -Pattern 'Runtime check|exited with|could not be started|Finding:|still missing|after .*: (present|missing)' | ForEach-Object { $_.Line })
$lines | ForEach-Object { Write-Host $_ }
if (-not ($lines | Where-Object { $_ -match "$([regex]::Escape($pin.installers[0].file)) /install exited with" })) {
    throw 'The setup log shows no run of the ASP.NET Core Runtime installer.'
}
foreach ($framework in $DistillRequiredFrameworks) {
    Get-ChildItem -LiteralPath (Join-Path $root "shared\$framework") -Directory | ForEach-Object { Write-Host "now installed: $framework $($_.Name)" }
}
Write-Host 'The setup installed the .NET runtime it needed.'
