# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds the Distill package of one runtime identifier from a bundle folder of build-windows-bundle.ps1 (spec section 3.2) and, with
# -BuildInstaller, the setup program from it (installer\Distill.iss, Inno Setup 6). Runs on the build machine (CI); it downloads
# through Save-DistillPayload.ps1 and Get-DistillRuntimePin.ps1. Modelled on Klacks.Api deploy/native/windows/New-KlacksOfficePackage.ps1
# (structure copied; Windows PowerShell 5.1 instead of PowerShell 7, a bundle folder instead of a signed bundle ZIP, no region list,
# no update key yet: that comes with the updater, package P7).
#
# Output below -OutputDirectory:
#   package-<rid>-<flavour>\      the package folder Install-DistillPackage.ps1 expects (the expert path of P3 works on it as well):
#     bundle\                     the bundle folder, unchanged
#     pgsql\, vc_redist.<arch>.exe   PostgreSQL 19 and the Visual C++ redistributable (Save-DistillPayload.ps1)
#     scripts\                    the install scripts, the launcher and the port check of the setup
#     runtime.json                the .NET pin (Get-DistillRuntimePin.ps1)
#   runtime-<rid>-<flavour>\      the two Microsoft runtime installers (checked by SHA-512 and signature); only the store flavour
#                                 puts them into the setup
#   Distill-Setup-win-<arch>.exe or Distill-Setup-Store-win-<arch>.exe   with -BuildInstaller
#
# -Flavour web (default): the setup downloads the pinned runtime installers from Microsoft when the PC lacks the runtime (SHA-256 of
# the pin). -Flavour store: the setup carries the unchanged Microsoft installers (about 40 MB more) and never downloads, as the
# Microsoft Store asks of an EXE app (policy 10.2.9, owner decision 2026-12-16). Distill itself is framework-dependent in both.
# -SignToolCommand is an Inno Setup SignTool command line ('<signtool> sign ... $f') that signs the setup and its uninstaller; empty
# (the default, and always in the CI gate) means unsigned. Signing is package P6.
#
# Example: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\New-DistillPackage.ps1 -Rid win-x64 `
#            -BundleDirectory C:\build\distill-1.0.0-win-x64 -OutputDirectory C:\build\out -BuildInstaller
#
# Windows PowerShell 5.1 compatible on purpose.

#Requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64', 'win-arm64')][string]$Rid,
    [Parameter(Mandatory)][string]$BundleDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('web', 'store')][string]$Flavour = 'web',
    [switch]$BuildInstaller,
    [string]$IsccPath = '',
    [string]$SignToolCommand = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$Arch = $Rid.Substring('win-'.Length)
$PackageScripts = @('DistillInstallCommon.ps1', 'Install-Distill.ps1', 'Install-DistillPackage.ps1', 'Uninstall-Distill.ps1',
    'Get-DistillDiagnostics.ps1', 'Reset-DistillOwner.ps1', $DistillLauncherScriptName, 'Test-DistillSetupPorts.ps1')
$PostgresParts = @('bin', 'lib', 'share')
$ScriptsFolderName = 'scripts'
$RuntimePinFileName = 'runtime.json'
$InstallerScript = Join-Path $PSScriptRoot 'installer\Distill.iss'
$InnoSetupFolderName = 'Inno Setup 6'
$IsccFileName = 'ISCC.exe'
$AspNetCoreFramework = 'Microsoft.AspNetCore.App'
$NetCoreFramework = 'Microsoft.NETCore.App'

function Find-Iscc([string]$Explicit) {
    if ($Explicit) {
        if (-not (Test-Path -LiteralPath $Explicit)) { throw "$IsccFileName not found at '$Explicit'." }
        return $Explicit
    }
    $command = Get-Command $IsccFileName -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $folders = @(
        (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) "Programs\$InnoSetupFolderName"),
        (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) $InnoSetupFolderName),
        (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) $InnoSetupFolderName))
    foreach ($folder in $folders) {
        $candidate = Join-Path $folder $IsccFileName
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    throw "$IsccFileName (Inno Setup 6) not found; install it or pass -IsccPath."
}

function Get-FolderBytes([string]$Path) {
    return [long](Get-ChildItem -LiteralPath $Path -Recurse -File -Force | Measure-Object -Property Length -Sum).Sum
}

function Get-PinnedInstaller($Pin, [string]$Framework) {
    $installer = @($Pin.installers | Where-Object { $_.framework -eq $Framework }) | Select-Object -First 1
    if (-not $installer) { throw "$RuntimePinFileName names no installer for $Framework." }
    return $installer
}

$bundle = [System.IO.Path]::GetFullPath($BundleDirectory)
$release = Read-DistillRelease (Join-Path $bundle $DistillReleaseFileName)
if ($release.Rid -ne $Rid) { throw "The bundle $bundle is built for $($release.Rid), not for $Rid." }
$version = $release.Version

$output = [System.IO.Path]::GetFullPath($OutputDirectory)
$package = Join-Path $output "package-$Rid-$Flavour"
$runtime = Join-Path $output "runtime-$Rid-$Flavour"
foreach ($folder in @($package, $runtime)) {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
}

Write-DistillStep "Distill $version for $Rid, setup flavour $Flavour"
Copy-Item -Recurse -LiteralPath $bundle -Destination (Join-Path $package $DistillPackageBundleFolderName)
& (Join-Path $PSScriptRoot 'Save-DistillPayload.ps1') -Rid $Rid -OutputDirectory $package
$packageScriptFolder = Join-Path $package $ScriptsFolderName
New-Item -ItemType Directory -Force -Path $packageScriptFolder | Out-Null
foreach ($script in $PackageScripts) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination (Join-Path $packageScriptFolder $script) }

& (Join-Path $PSScriptRoot 'Get-DistillRuntimePin.ps1') -Rid $Rid -OutputDirectory $runtime
Move-Item -LiteralPath (Join-Path $runtime $RuntimePinFileName) -Destination (Join-Path $package $RuntimePinFileName)
$pin = Get-Content -Raw -LiteralPath (Join-Path $package $RuntimePinFileName) | ConvertFrom-Json
foreach ($part in $PostgresParts) {
    if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $package $DistillPostgresFolderName) $part))) { throw "The package has no PostgreSQL $part folder." }
}
Write-Host "Package: $package" -ForegroundColor Green

if (-not $BuildInstaller) { return }

$iscc = Find-Iscc $IsccPath
$aspNetCore = Get-PinnedInstaller $pin $AspNetCoreFramework
$netCore = Get-PinnedInstaller $pin $NetCoreFramework
$installedBytes = (Get-FolderBytes (Join-Path $package $DistillPackageBundleFolderName)) + (Get-FolderBytes (Join-Path $package $DistillPostgresFolderName))
Write-Host "Installed size: $([math]::Round($installedBytes / 1MB)) MB"
$isccArguments = @('/Qp', "/DVersion=$version", "/DVersionCore=$($version.Split('-')[0])", "/DArch=$Arch", "/DFlavour=$Flavour",
    "/DSourceDir=$package", "/DRuntimeDir=$runtime", "/DOutputDir=$output", "/DInstalledSizeBytes=$installedBytes",
    "/DRuntimeVersion=$($pin.version)",
    "/DAspNetCoreFile=$($aspNetCore.file)", "/DAspNetCoreUrl=$($aspNetCore.url)", "/DAspNetCoreSha256=$($aspNetCore.sha256)",
    "/DNetCoreFile=$($netCore.file)", "/DNetCoreUrl=$($netCore.url)", "/DNetCoreSha256=$($netCore.sha256)")
# Windows PowerShell 5.1 drops an empty string argument to a native program, so the signing pair is only added when it has a value.
if ($SignToolCommand) { $isccArguments += @('/DSign', "/Ssigntool=$SignToolCommand") }
$isccArguments += $InstallerScript
& $iscc @isccArguments
if ($LASTEXITCODE -ne 0) { throw "$IsccFileName failed with exit code $LASTEXITCODE." }

$setupName = "Distill-Setup-win-$Arch.exe"
if ($Flavour -eq 'store') { $setupName = "Distill-Setup-Store-win-$Arch.exe" }
$setupPath = Join-Path $output $setupName
if (-not (Test-Path -LiteralPath $setupPath)) { throw "Inno Setup did not produce $setupPath." }
Write-Host "Setup: $setupPath ($([math]::Round((Get-Item -LiteralPath $setupPath).Length / 1MB)) MB)" -ForegroundColor Green
