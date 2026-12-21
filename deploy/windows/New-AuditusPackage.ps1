# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds the Auditus package of one runtime identifier from a bundle folder of build-windows-bundle.ps1 (spec section 3.2) and, with
# -BuildInstaller, the setup program from it (installer\Auditus.iss, Inno Setup 6). Runs on the build machine (CI); it downloads
# through Save-AuditusPayload.ps1 and Get-AuditusRuntimePin.ps1. Modelled on Klacks.Api deploy/native/windows/New-KlacksOfficePackage.ps1
# (structure copied; Windows PowerShell 5.1 instead of PowerShell 7, a bundle folder instead of a signed bundle ZIP, no region list,
# no update key yet: that comes with the updater, package P7).
#
# Output below -OutputDirectory:
#   package-<rid>-<flavour>\      the package folder Install-AuditusPackage.ps1 expects (the expert path of P3 works on it as well):
#     bundle\                     the bundle folder, unchanged
#     pgsql\, vc_redist.<arch>.exe   PostgreSQL 19 and the Visual C++ redistributable (Save-AuditusPayload.ps1)
#     scripts\                    the install scripts, the launcher and the port and runtime checks of the setup
#     runtime.json                the .NET pin (Get-AuditusRuntimePin.ps1): what the setup installs when a framework is below the
#                                 minimum of RELEASE
#   runtime-<rid>-<flavour>\      the two Microsoft runtime installers (checked by SHA-512 and signature); only the store flavour
#                                 puts them into the setup
#   Auditus-Setup-win-<arch>.exe or Auditus-Setup-Store-win-<arch>.exe   with -BuildInstaller
#
# -Flavour web (default): the setup downloads the pinned runtime installers from Microsoft when the PC lacks the runtime (SHA-256 of
# the pin; a PC with the runtime at or above the minimum of RELEASE needs no internet connection). -Flavour store: the setup carries the unchanged Microsoft installers (about 40 MB more) and never downloads, as the
# Microsoft Store asks of an EXE app (policy 10.2.9, owner decision 2026-12-16). Auditus itself is framework-dependent in both.
# -SignToolCommand is an Inno Setup SignTool command line ('<signtool> sign ... $f') that signs the setup and its uninstaller; empty
# (the default, and always in the CI gate) means unsigned. Signing is package P6. Inno Setup must be 6.4 or newer (its temporary
# folder is protected against other users from 6.4 on); the script refuses an older or unknown one, and Auditus.iss checks it again.
# Every pin value is checked here before it reaches the setup script (Auditus.iss checks the shapes again).
#
# Example: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\New-AuditusPackage.ps1 -Rid win-x64 `
#            -BundleDirectory C:\build\auditus-1.0.0-win-x64 -OutputDirectory C:\build\out -BuildInstaller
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
. (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')

$PackageScripts = @('AuditusInstallCommon.ps1', 'Install-Auditus.ps1', 'Install-AuditusPackage.ps1', 'Uninstall-Auditus.ps1',
    'Get-AuditusDiagnostics.ps1', 'Reset-AuditusOwner.ps1', $AuditusLauncherScriptName, 'Test-AuditusSetupPorts.ps1',
    'Test-AuditusSetupRuntime.ps1')
$PostgresParts = @('bin', 'lib', 'share')
$InstallerScript = Join-Path $PSScriptRoot 'installer\Auditus.iss'
$InnoSetupFolderName = 'Inno Setup 6'
$IsccFileName = 'ISCC.exe'
$InnoSetupUninstallKey = 'Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1'
$InnoSetupUninstallKeys = @("HKLM:\SOFTWARE\WOW6432Node\$InnoSetupUninstallKey", "HKLM:\SOFTWARE\$InnoSetupUninstallKey", "HKCU:\Software\$InnoSetupUninstallKey")
$MinimumInnoSetupVersion = [Version]'6.4'
$PinVersionPattern = '^\d+\.\d+\.\d+$'
$PinFileNamePattern = '^[A-Za-z0-9._-]+$'
$PinSha256Pattern = '^[0-9a-f]{64}$'
$PinDownloadHost = 'https://builds.dotnet.microsoft.com/'

function Find-Iscc([string]$Explicit) {
    if ($Explicit) {
        if (-not (Test-Path -LiteralPath $Explicit)) { throw "$IsccFileName not found at '$Explicit'." }
        return $Explicit
    }
    foreach ($key in $InnoSetupUninstallKeys) {
        $entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if (-not $entry -or -not $entry.InstallLocation) { continue }
        $candidate = Join-Path $entry.InstallLocation $IsccFileName
        if (Test-Path -LiteralPath $candidate) { return $candidate }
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

# The version of the Inno Setup installation that holds the compiler (DisplayVersion of its uninstall entry, machine or user
# installation); throws when it is older than 6.4 or cannot be found (ISCC.exe carries no version resource).
function Assert-InnoSetupVersion([string]$Iscc) {
    $folder = (Split-Path -Parent ([System.IO.Path]::GetFullPath($Iscc))).TrimEnd([char]92)
    foreach ($key in $InnoSetupUninstallKeys) {
        $entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if (-not $entry -or -not $entry.InstallLocation) { continue }
        if ($entry.InstallLocation.TrimEnd([char]92) -ne $folder) { continue }
        $version = $null
        if (-not [Version]::TryParse([string]$entry.DisplayVersion, [ref]$version)) { break }
        if ($version -lt $MinimumInnoSetupVersion) { throw "Inno Setup $version in $folder is too old; Auditus needs $MinimumInnoSetupVersion or newer." }
        Write-Host "Inno Setup $version in $folder"
        return
    }
    throw "The version of the Inno Setup in $folder is unknown; Auditus needs Inno Setup $MinimumInnoSetupVersion or newer, installed by its setup."
}

function Get-FolderBytes([string]$Path) {
    return [long](Get-ChildItem -LiteralPath $Path -Recurse -File -Force | Measure-Object -Property Length -Sum).Sum
}

function Get-PinnedInstaller($Pin, [string]$Framework) {
    $installer = @($Pin.installers | Where-Object { $_.framework -eq $Framework }) | Select-Object -First 1
    if (-not $installer) { throw "$AuditusRuntimePinFileName names no installer for $Framework." }
    if ([string]$installer.file -notmatch $PinFileNamePattern) { throw "$AuditusRuntimePinFileName names an invalid file for $Framework." }
    if ([string]$installer.sha256 -cnotmatch $PinSha256Pattern) { throw "$AuditusRuntimePinFileName names no SHA-256 for $Framework." }
    $url = [string]$installer.url
    if (-not $url.StartsWith($PinDownloadHost, [StringComparison]::Ordinal) -or -not $url.EndsWith('/' + $installer.file, [StringComparison]::Ordinal)) {
        throw "$AuditusRuntimePinFileName names an address outside $PinDownloadHost for $Framework."
    }
    return $installer
}

$bundle = [System.IO.Path]::GetFullPath($BundleDirectory)
$release = Read-AuditusRelease (Join-Path $bundle $AuditusReleaseFileName)
if ($release.Rid -ne $Rid) { throw "The bundle $bundle is built for $($release.Rid), not for $Rid." }
$version = $release.Version

$output = [System.IO.Path]::GetFullPath($OutputDirectory)
$package = Join-Path $output "package-$Rid-$Flavour"
$runtime = Join-Path $output "runtime-$Rid-$Flavour"
foreach ($folder in @($package, $runtime)) {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
}

Write-DistillStep "Auditus $version for $Rid, setup flavour $Flavour"
Copy-Item -Recurse -LiteralPath $bundle -Destination (Join-Path $package $AuditusPackageBundleFolderName)
& (Join-Path $PSScriptRoot 'Save-AuditusPayload.ps1') -Rid $Rid -OutputDirectory $package
$packageScriptFolder = Join-Path $package $AuditusScriptsFolderName
New-Item -ItemType Directory -Force -Path $packageScriptFolder | Out-Null
foreach ($script in $PackageScripts) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination (Join-Path $packageScriptFolder $script) }

& (Join-Path $PSScriptRoot 'Get-AuditusRuntimePin.ps1') -Rid $Rid -OutputDirectory $runtime
Move-Item -LiteralPath (Join-Path $runtime $AuditusRuntimePinFileName) -Destination (Join-Path $package $AuditusRuntimePinFileName)
$pin = Get-Content -Raw -LiteralPath (Join-Path $package $AuditusRuntimePinFileName) | ConvertFrom-Json
if ([string]$pin.version -notmatch $PinVersionPattern) { throw "$AuditusRuntimePinFileName names no runtime version of the form x.y.z." }
foreach ($part in $PostgresParts) {
    if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $package $AuditusPostgresFolderName) $part))) { throw "The package has no PostgreSQL $part folder." }
}
Write-Host "Package: $package" -ForegroundColor Green

if (-not $BuildInstaller) { return }

$iscc = Find-Iscc $IsccPath
Assert-InnoSetupVersion $iscc
$aspNetCore = Get-PinnedInstaller $pin $AuditusAspNetCoreFramework
$netCore = Get-PinnedInstaller $pin $AuditusNetCoreFramework
$setupBaseName = Get-AuditusSetupBaseName $Rid $Flavour
$installedBytes = (Get-FolderBytes (Join-Path $package $AuditusPackageBundleFolderName)) + (Get-FolderBytes (Join-Path $package $AuditusPostgresFolderName))
Write-Host "Installed size: $([math]::Round($installedBytes / 1MB)) MB"
$isccArguments = @('/Qp', "/DVersion=$version", "/DVersionCore=$($version.Split('-')[0])", "/DArch=$(Get-AuditusArchitecture $Rid)", "/DFlavour=$Flavour", "/DSetupBaseName=$setupBaseName",
    "/DSourceDir=$package", "/DRuntimeDir=$runtime", "/DOutputDir=$output", "/DInstalledSizeBytes=$installedBytes",
    "/DRuntimeVersion=$($pin.version)",
    "/DAspNetCoreFile=$($aspNetCore.file)", "/DAspNetCoreUrl=$($aspNetCore.url)", "/DAspNetCoreSha256=$($aspNetCore.sha256)",
    "/DNetCoreFile=$($netCore.file)", "/DNetCoreUrl=$($netCore.url)", "/DNetCoreSha256=$($netCore.sha256)")
# Windows PowerShell 5.1 drops an empty string argument to a native program, so the signing pair is only added when it has a value.
if ($SignToolCommand) { $isccArguments += @('/DSign', "/Ssigntool=$SignToolCommand") }
$isccArguments += $InstallerScript
& $iscc @isccArguments
if ($LASTEXITCODE -ne 0) { throw "$IsccFileName failed with exit code $LASTEXITCODE." }

$setupPath = Join-Path $output "$setupBaseName.exe"
if (-not (Test-Path -LiteralPath $setupPath)) { throw "Inno Setup did not produce $setupPath." }
Write-Host "Setup: $setupPath ($([math]::Round((Get-Item -LiteralPath $setupPath).Length / 1MB)) MB)" -ForegroundColor Green
