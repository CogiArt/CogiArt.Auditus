# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds one unsigned Distill bundle folder for Windows (spec docs/superpowers/specs/2026-12-14-klacks-distill-windows-installer-design.md
# in the super repository, section 3.1), the Windows counterpart of deploy/build-release.sh. Runs under Windows PowerShell 5.1 and
# PowerShell 7, from a checkout of this repository (never from a copy of the script alone):
#   - the UI (npm ci --ignore-scripts, npm run build) into Klacks.Distill.Api\wwwroot, as on Linux;
#   - app\  the API, dotnet publish -r <Rid> --self-contained false -p:Version=<Version> (framework-dependent: the PC needs the
#           .NET and ASP.NET Core runtimes 10.0, the installer checks them), with the apphost Klacks.Distill.Api.exe the Windows
#           service runs; the published product version must equal -Version;
#   - app\vault-extension\distill-vault-extension.zip  the channel vault's browser extension (npm ci --ignore-scripts,
#           npm run build), manifest.json at the top of the zip, outside wwwroot as on Linux;
#   - stt\  Klacks.Stt at the tag v<deploy/stt-version>, which must be exactly the commit of deploy/stt-commit (a moved tag stops
#           the build), framework-dependent for the same runtime identifier;
#   - app\ and stt\ keep only appsettings.json: every other appsettings*.json (appsettings.Development.json, and any local file
#           that git ignores but the publish would copy) is removed, so a local setting never ships;
#   - RELEASE  version, commit, whether the source tree had changes, rid, Stt tag and commit, the minimum runtime versions (from
#           the runtimeconfig files), SHA-256 of the extension zip.
# Not in the bundle: the WhatsApp helper and distill-sm (no WhatsApp on the PC; the Signal helper keeps its own download button),
# INSTALL-WITH-AI.md (a guide for the Linux server), and updater\ (Klacks.Distill.Updater comes with package P7).
# Before RELEASE is written, Assert-PeMachine.ps1 checks that every PE file matches -Rid or is pure IL. The result is a folder,
# not a ZIP: the ZIP and its SHA-256 are made after the Authenticode signing (spec 8.3, package P6).
# A source tree with uncommitted changes stops the build unless -AllowModifiedTree is given; RELEASE then says "tree modified".
#
# Parameters: Rid = win-x64 or win-arm64; Version = SemVer of the product (X.Y.Z or X.Y.Z-label); OutputDirectory = where the
# folder distill-<Version>-<Rid> is written (an existing one is replaced); AllowModifiedTree = build from a tree with changes.
#
# Example: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\build-windows-bundle.ps1 -Rid win-x64 -Version 1.0.0 -OutputDirectory C:\build\distill

#Requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64', 'win-arm64')][string]$Rid,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.-]*)?\z')][string]$Version,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$AllowModifiedTree
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$SttRepository = 'https://github.com/HeribertG/Klacks.Stt.git'
$SttVersionPattern = '^\d+\.\d+\.\d+\z'
$CommitPattern = '^[0-9a-f]{40}\z'
$ShippedSettingsFile = 'appsettings.json'
$BuildMetadataSeparator = '+'
$Utf8WithoutBom = New-Object System.Text.UTF8Encoding $false

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:NG_CLI_ANALYTICS = 'false'

function Invoke-Native([string]$Description, [scriptblock]$Command) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $Command | Out-Host
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0) { throw "$Description failed (exit code $code)." }
}

function Read-NativeLine([string]$Description, [scriptblock]$Command) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & $Command
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0) { throw "$Description failed (exit code $code)." }
    return (@($output) -join "`n").Trim()
}

function Read-Pin([string]$Path, [string]$Pattern, [string]$Meaning) {
    if (-not (Test-Path -LiteralPath $Path)) { throw "$Path is missing." }
    $value = ([IO.File]::ReadAllText($Path)) -replace '\s', ''
    if ($value -notmatch $Pattern) { throw "$Path is not $Meaning." }
    return $value
}

function Assert-File([string]$Path, [string]$Message) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw $Message }
}

function Invoke-NpmBuild([string]$Folder) {
    Push-Location $Folder
    try {
        Invoke-Native "npm ci in $Folder" { npm ci --ignore-scripts --no-audit --no-fund --loglevel=error }
        Invoke-Native "npm run build in $Folder" { npm run build --silent }
    }
    finally {
        Pop-Location
    }
}

function New-SortedZip([string]$SourceFolder, [string]$ZipPath) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $root = (Resolve-Path -LiteralPath $SourceFolder).Path.TrimEnd('\') + '\'
    $files = Get-ChildItem -LiteralPath $root -Recurse -File |
        ForEach-Object { [pscustomobject]@{ Path = $_.FullName; Name = $_.FullName.Substring($root.Length).Replace('\', '/') } }
    $sorted = [Collections.Generic.List[object]]::new()
    $sorted.AddRange([object[]]@($files))
    $sorted.Sort([Comparison[object]] { param($a, $b) [string]::CompareOrdinal($a.Name, $b.Name) })
    $archive = [IO.Compression.ZipFile]::Open($ZipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $sorted) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $file.Path, $file.Name, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Remove-LocalSettings([string]$Folder) {
    Get-ChildItem -LiteralPath $Folder -File -Filter 'appsettings*.json' |
        Where-Object { $_.Name -ne $ShippedSettingsFile } |
        ForEach-Object { Write-Host "Not shipped: $($_.Name)"; Remove-Item -LiteralPath $_.FullName -Force }
}

function Get-RuntimeMinimums([string[]]$RuntimeConfigFiles) {
    $minimums = @{}
    foreach ($file in $RuntimeConfigFiles) {
        $options = (Get-Content -Raw -LiteralPath $file | ConvertFrom-Json).runtimeOptions
        $frameworks = @()
        if ($options.PSObject.Properties.Name -contains 'frameworks') { $frameworks += $options.frameworks }
        if ($options.PSObject.Properties.Name -contains 'framework') { $frameworks += $options.framework }
        if ($frameworks.Count -eq 0) { throw "$file names no shared framework; the bundle must be framework-dependent." }
        foreach ($framework in $frameworks) {
            $known = $minimums[$framework.name]
            if (-not $known -or [version]$framework.version -gt [version]$known) { $minimums[$framework.name] = $framework.version }
        }
    }
    return $minimums
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$apiProject = Join-Path $repoRoot 'Klacks.Distill.Api\Klacks.Distill.Api.csproj'
$uiFolder = Join-Path $repoRoot 'Klacks.Distill.Ui'
$extensionFolder = Join-Path $repoRoot 'Klacks.Distill.Extension'
$builtUiIndex = Join-Path $repoRoot 'Klacks.Distill.Api\wwwroot\index.html'

$sttVersion = Read-Pin (Join-Path $repoRoot 'deploy\stt-version') $SttVersionPattern 'X.Y.Z'
$sttCommit = Read-Pin (Join-Path $repoRoot 'deploy\stt-commit') $CommitPattern 'a full commit hash'

$commit = Read-NativeLine 'git rev-parse' { git -C $repoRoot rev-parse HEAD }
$changes = Read-NativeLine 'git status' { git -C $repoRoot status --porcelain }
$tree = if ($changes) { 'modified' } else { 'clean' }
if ($changes -and -not $AllowModifiedTree) {
    throw "The source tree has uncommitted changes; RELEASE would name a commit that is not what was built. Commit them or pass -AllowModifiedTree.`n$changes"
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$stage = Join-Path $output "distill-$Version-$Rid"
$work = Join-Path $output "work-$Rid"
foreach ($folder in @($stage, $work)) {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
New-Item -ItemType Directory -Force -Path $stage, $work | Out-Null

try {
    Write-Host '== UI'
    Invoke-NpmBuild $uiFolder
    Assert-File $builtUiIndex 'The UI build left no index.html in Klacks.Distill.Api\wwwroot.'

    Write-Host "== API $Version $Rid"
    $app = Join-Path $stage 'app'
    Invoke-Native 'dotnet publish of the API' {
        dotnet publish $apiProject -c Release -r $Rid --self-contained false "-p:Version=$Version" -o $app -v quiet -nologo
    }
    Remove-LocalSettings $app
    Assert-File (Join-Path $app 'Klacks.Distill.Api.exe') 'The API publish has no Klacks.Distill.Api.exe (the Windows service needs the apphost).'
    Assert-File (Join-Path $app 'wwwroot\index.html') 'The API publish carries no wwwroot\index.html.'
    $published = (Get-Item -LiteralPath (Join-Path $app 'Klacks.Distill.Api.dll')).VersionInfo.ProductVersion
    $publishedVersion = $published.Split($BuildMetadataSeparator)[0]
    if ($publishedVersion -ne $Version) { throw "The published API reports version '$published', expected '$Version'." }

    Write-Host '== Vault extension'
    Invoke-NpmBuild $extensionFolder
    $extensionDist = Join-Path $extensionFolder 'dist'
    Assert-File (Join-Path $extensionDist 'manifest.json') 'The extension build left no manifest.json.'
    $extensionZip = Join-Path $app 'vault-extension\distill-vault-extension.zip'
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $extensionZip) | Out-Null
    New-SortedZip $extensionDist $extensionZip
    $extensionSha = (Get-FileHash -Algorithm SHA256 -LiteralPath $extensionZip).Hash.ToLowerInvariant()

    Write-Host "== Klacks.Stt $sttVersion"
    $sttSource = Join-Path $work 'stt-src'
    Invoke-Native 'git clone of Klacks.Stt' {
        git -c advice.detachedHead=false clone --quiet --depth 1 --branch "v$sttVersion" $SttRepository $sttSource
    }
    $sttHead = Read-NativeLine 'git rev-parse of Klacks.Stt' { git -C $sttSource rev-parse HEAD }
    if ($sttHead -ne $sttCommit) { throw "Klacks.Stt v$sttVersion is $sttHead, not the pinned commit $sttCommit of deploy/stt-commit." }
    $stt = Join-Path $stage 'stt'
    Invoke-Native 'dotnet publish of Klacks.Stt' {
        dotnet publish (Join-Path $sttSource 'Klacks.Stt\Klacks.Stt.csproj') -c Release -r $Rid --self-contained false -o $stt -v quiet -nologo
    }
    Remove-LocalSettings $stt
    Assert-File (Join-Path $stt 'Klacks.Stt.exe') 'The Klacks.Stt publish has no Klacks.Stt.exe (the Windows service needs the apphost).'

    Write-Host "== PE gate $Rid"
    & (Join-Path $PSScriptRoot 'Assert-PeMachine.ps1') -Root $stage -Rid $Rid

    $runtimeConfigs = @(Get-ChildItem -LiteralPath $stage -Recurse -File -Filter '*.runtimeconfig.json' | ForEach-Object { $_.FullName })
    $minimums = Get-RuntimeMinimums $runtimeConfigs
    $lines = @(
        "version $Version",
        "commit $commit",
        "tree $tree",
        "rid $Rid",
        "stt $sttVersion",
        "stt-commit $sttCommit"
    )
    foreach ($name in ($minimums.Keys | Sort-Object)) { $lines += "runtime $name $($minimums[$name])" }
    $lines += "vault-extension-sha256 $extensionSha"
    [IO.File]::WriteAllText((Join-Path $stage 'RELEASE'), (($lines -join "`n") + "`n"), $Utf8WithoutBom)
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}

Write-Host "BUNDLE_FOLDER=$stage"
