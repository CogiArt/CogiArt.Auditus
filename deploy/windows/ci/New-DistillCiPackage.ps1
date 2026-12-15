# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only (job install of .github/workflows/distill-windows-bundle.yml): lays out a package folder as Install-DistillPackage.ps1
# expects it (bundle\, pgsql\, vc_redist.<arch>.exe, scripts\) from the downloaded bundle artifact and Save-DistillPayload.ps1.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Rid,
    [Parameter(Mandatory = $true)][string]$ArtifactDirectory,
    [Parameter(Mandatory = $true)][string]$PackageDirectory
)

$ErrorActionPreference = 'Stop'
$scripts = Split-Path -Parent $PSScriptRoot
. (Join-Path $scripts 'DistillInstallCommon.ps1')

$BundleFolderPattern = 'distill-*'
$ScriptsFolderName = 'scripts'

& (Join-Path $scripts 'Save-DistillPayload.ps1') -Rid $Rid -OutputDirectory $PackageDirectory
$bundle = $ArtifactDirectory
if (-not (Test-Path -LiteralPath (Join-Path $ArtifactDirectory $DistillReleaseFileName))) {
    $bundle = (Get-ChildItem -LiteralPath $ArtifactDirectory -Directory -Filter $BundleFolderPattern | Select-Object -First 1).FullName
}
Copy-Item -Recurse -LiteralPath $bundle -Destination (Join-Path $PackageDirectory $DistillPackageBundleFolderName)
$packageScripts = Join-Path $PackageDirectory $ScriptsFolderName
New-Item -ItemType Directory -Force -Path $packageScripts | Out-Null
Copy-Item -Path (Join-Path $scripts '*.ps1') -Destination $packageScripts
Get-Content -LiteralPath (Join-Path (Join-Path $PackageDirectory $DistillPackageBundleFolderName) $DistillReleaseFileName)
