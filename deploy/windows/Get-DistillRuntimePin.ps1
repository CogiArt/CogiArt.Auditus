# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Pins the .NET runtime the Distill setup installs when a PC lacks it (spec section 4). Runs on the build machine only (it downloads),
# called by New-DistillPackage.ps1. It reads Microsoft's release metadata of the channel
# (https://builds.dotnet.microsoft.com/dotnet/release-metadata/<channel>/releases.json), takes the latest release of the channel at
# build time and, for the runtime identifier, the two installers Distill needs (B9): the ASP.NET Core Runtime
# (aspnetcore-runtime-<v>-<rid>.exe, Microsoft.AspNetCore.App) and the .NET Runtime (dotnet-runtime-<v>-<rid>.exe,
# Microsoft.NETCore.App). Each installer is downloaded once from builds.dotnet.microsoft.com and must match the SHA-512 Microsoft
# publishes in the metadata ("hash", 128 hex digits; checked against a download on 2026-12-16), carry a valid Authenticode signature
# whose certificate names the organisation Microsoft Corporation (the signer's common name is ".NET", so the organisation field is
# compared, not the common name) and have its own file name as original file name. Only then the SHA-256 the setup checks after its
# own download is computed (Inno Setup's DownloadTemporaryFile takes SHA-256).
#
# Output in -OutputDirectory: the two installers (the store flavour carries them inside the setup; the web flavour only keeps their
# address and SHA-256) and runtime.json:
#   { channel, version, releaseDate, rid, source, installers: [ { framework, file, url, sha512, sha256, size } ] }
# The ASP.NET Core Runtime comes first: the setup runs it first and the .NET Runtime only when Microsoft.NETCore.App is still missing.
# Both installers must have the same version (Distill takes one runtime minimum); otherwise the script stops.
#
# Example: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\Get-DistillRuntimePin.ps1 -Rid win-x64 -OutputDirectory C:\build\runtime
#
# Windows PowerShell 5.1 compatible on purpose.

#Requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64', 'win-arm64')][string]$Rid,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidatePattern('^\d+\.\d+$')][string]$Channel = '10.0'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')

$MetadataBaseUrl = 'https://builds.dotnet.microsoft.com/dotnet/release-metadata'
$DownloadHost = 'https://builds.dotnet.microsoft.com/'
$PinFileName = 'runtime.json'
$Sha512Pattern = '^[0-9a-f]{128}$'
$OrganisationPrefix = 'O='
# Metadata section, file name in the metadata and framework, in the order the setup runs them.
$Installers = @(
    @{ Section = 'aspnetcore-runtime'; Name = "aspnetcore-runtime-$Rid.exe"; Framework = 'Microsoft.AspNetCore.App' },
    @{ Section = 'runtime'; Name = "dotnet-runtime-$Rid.exe"; Framework = 'Microsoft.NETCore.App' })

[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'

# Throws unless the file has a valid Authenticode signature whose certificate names the organisation Microsoft Corporation and whose
# original file name is the file's own name.
function Assert-MicrosoftRuntimeInstaller([string]$Path) {
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid') { throw "'$Path' has no valid signature ($($signature.Status))." }
    $fields = $signature.SignerCertificate.SubjectName.Format($true) -split "`r?`n" | ForEach-Object { $_.Trim() }
    if ($fields -notcontains ($OrganisationPrefix + $DistillMicrosoftPublisher)) {
        throw "'$Path' is signed by '$($signature.SignerCertificate.Subject)', not by $DistillMicrosoftPublisher."
    }
    $original = (Get-Item -LiteralPath $Path).VersionInfo.OriginalFilename
    if ($original -ne (Split-Path -Leaf $Path)) { throw "'$Path' has the original file name '$original'." }
}

$output = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $output | Out-Null

$metadataUrl = "$MetadataBaseUrl/$Channel/releases.json"
Write-DistillStep "Reading $metadataUrl"
$response = Invoke-WebRequest -UseBasicParsing -Uri $metadataUrl
$content = $response.Content
if ($content -is [byte[]]) { $content = [System.Text.Encoding]::UTF8.GetString($content) }
$metadata = $content | ConvertFrom-Json
$latest = [string]$metadata.'latest-release'
$release = @($metadata.releases | Where-Object { $_.'release-version' -eq $latest }) | Select-Object -First 1
if (-not $release) { throw "$metadataUrl lists no release $latest." }

$pinned = @()
$versions = @()
foreach ($installer in $Installers) {
    $section = $release.($installer.Section)
    $file = @($section.files | Where-Object { $_.name -eq $installer.Name -and $_.rid -eq $Rid }) | Select-Object -First 1
    if (-not $file) { throw "Release $latest has no $($installer.Name)." }
    $url = [string]$file.url
    $sha512 = ([string]$file.hash).ToLowerInvariant()
    if (-not $url.StartsWith($DownloadHost, [StringComparison]::Ordinal)) { throw "$($installer.Name) is not served from $DownloadHost ($url)." }
    if ($sha512 -notmatch $Sha512Pattern) { throw "$($installer.Name) has no SHA-512 in the metadata." }
    $leaf = $url.Substring($url.LastIndexOf('/') + 1)
    $path = Join-Path $output $leaf
    Write-DistillStep "Downloading $leaf"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $path
    $actual = (Get-FileHash -Algorithm SHA512 -LiteralPath $path).Hash.ToLowerInvariant()
    if ($actual -ne $sha512) { throw "$leaf has SHA-512 $actual, Microsoft publishes $sha512." }
    Assert-MicrosoftRuntimeInstaller $path
    $versions += [string]$section.version
    $pinned += [ordered]@{
        framework = $installer.Framework
        file = $leaf
        url = $url
        sha512 = $sha512
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
        size = (Get-Item -LiteralPath $path).Length
    }
}
if (@($versions | Sort-Object -Unique).Count -ne 1) { throw "The runtime installers of release $latest have different versions ($($versions -join ', '))." }

$pin = [ordered]@{
    channel = $Channel
    version = $versions[0]
    releaseDate = [string]$release.'release-date'
    rid = $Rid
    source = $metadataUrl
    installers = $pinned
}
$pinPath = Join-Path $output $PinFileName
[System.IO.File]::WriteAllText($pinPath, ($pin | ConvertTo-Json -Depth 4), (New-Object System.Text.ASCIIEncoding))
Write-Host ".NET $($versions[0]) for $Rid pinned in $pinPath (SHA-512 and Microsoft signature checked)." -ForegroundColor Green
