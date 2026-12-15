# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Stages the third-party parts a Distill installation needs next to the bundle, so the elevated install script never downloads
# anything itself (as in Klacks): PostgreSQL 19 for the runtime identifier from the pin file postgres.json (win-x64: the EDB binaries
# zip, win-arm64: the engine zip of the Klacks.Api release postgres-engine-19.0-pgvector0.8.7-r2; both checked against their SHA-256
# before anything is unpacked, only bin, lib and share are kept) and the Visual C++ redistributable of the architecture, which must
# carry a valid Microsoft signature (Microsoft replaces the file in place, so a hash pin would break; the signature is the check).
# Used by the CI install job now and by the package build of P4 later.
#
# Output: <OutputDirectory>\pgsql\{bin,lib,share} and <OutputDirectory>\vc_redist.<arch>.exe (an existing output is replaced).
#
# Example: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\Save-DistillPayload.ps1 -Rid win-x64 -OutputDirectory C:\build\payload
#
# Windows PowerShell 5.1 compatible on purpose.

#Requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64', 'win-arm64')][string]$Rid,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$PinFile = Join-Path $PSScriptRoot 'postgres.json'
$PostgresParts = @('bin', 'lib', 'share')
$VcRedistBaseUrl = 'https://aka.ms/vs/17/release'
$Sha256Pattern = '^[0-9a-f]{64}$'

# Downloads in Windows PowerShell 5.1: TLS 1.2 is not always on, and the progress bar slows Invoke-WebRequest down a lot.
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'

$pins = Get-Content -Raw -LiteralPath $PinFile | ConvertFrom-Json
$pinEntry = $pins.PSObject.Properties[$Rid]
if (-not $pinEntry) { throw "$PinFile has no entry for $Rid." }
$pin = $pinEntry.Value
if ($pin.sha256 -notmatch $Sha256Pattern) { throw "$PinFile names no SHA-256 for $Rid." }

$output = [System.IO.Path]::GetFullPath($OutputDirectory)
$download = Join-Path $output 'download'
$expanded = Join-Path $output 'expanded'
$pgsql = Join-Path $output 'pgsql'
foreach ($folder in @($download, $expanded, $pgsql)) {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
}

Write-DistillStep "Downloading PostgreSQL $($pins.version) for $Rid"
$zip = Join-Path $download 'postgres.zip'
Invoke-WebRequest -UseBasicParsing -Uri $pin.url -OutFile $zip
$actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
if ($actual -ne $pin.sha256) { throw "PostgreSQL zip has SHA-256 $actual, the pin is $($pin.sha256); nothing was unpacked." }
Expand-Archive -LiteralPath $zip -DestinationPath $expanded
$root = $expanded
if ($pin.root) { $root = Join-Path $expanded $pin.root }
foreach ($part in $PostgresParts) {
    Move-Item -LiteralPath (Join-Path $root $part) -Destination (Join-Path $pgsql $part)
}
$major = Get-DistillPostgresBinaryMajor (Join-Path $pgsql 'bin')
if ($major -ne [int]$pins.major) { throw "The PostgreSQL binaries are version $major, the pin names $($pins.major)." }
if ((Get-DistillPeRid (Join-Path $pgsql 'bin\postgres.exe')) -ne $Rid) { throw "postgres.exe is not built for $Rid." }
Remove-Item -LiteralPath $expanded, $download -Recurse -Force

$architecture = $Rid.Substring('win-'.Length)
$vcRedist = Join-Path $output "vc_redist.$architecture.exe"
Write-DistillStep "Downloading the Microsoft Visual C++ redistributable ($architecture)"
Invoke-WebRequest -UseBasicParsing -Uri "$VcRedistBaseUrl/vc_redist.$architecture.exe" -OutFile $vcRedist
Assert-DistillVcRedistSignature $vcRedist

Write-Host "PostgreSQL $($pins.version) ($Rid, SHA-256 $actual) in $pgsql; $vcRedist signed by Microsoft." -ForegroundColor Green
