# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Builds an Auditus release on the build runner and installs it on the Auditus server (native installation, docs/deployment.md).
# Steps: a git bundle of -Ref (works for local branches that are never pushed) goes to the runner; build-release.sh builds UI, API,
# WhatsApp helper and Klacks.Stt there under the runner's heavy lock (the Signal helper auditus-sm is not built: this script downloads
# the linux-amd64 binary and its notices from the sm-build release in deploy/auditus-sm.pin with the owner's gh, a draft is enough,
# checks both against the pinned SHA-256 and sends them along; when the commit pins the CogiArt.Common library as the submodule
# common/CogiArt.Common, a second git bundle of the library at exactly the gitlink commit goes along, made from the local submodule, which
# must be initialised and hold that commit: `git submodule update --init`); the archive comes back to THIS computer and goes on to the
# server (the server's key never leaves this computer, the runner never talks to the server); install-release.sh on the server
# writes an encrypted dump first, unpacks, switches /opt/auditus/current, restarts the services, checks them and switches back on a
# failed check. While the first setup is open, the end of the install shows the setup link (it holds the one-time setup code); with
# -HideSetupLink it only names `sudo auditus-setup-link`. Prints no other secret.
#
# -RepositoryPath: the Auditus working copy to build from (default: the repository this script lies in)
# -Ref:            commit, branch or tag to build (default HEAD)
# -SkipInstall:    only build and fetch the archive
# -HideSetupLink:  do not print the setup link (for agents and automation, whose output is logged); the owner then runs
#                  `sudo auditus-setup-link` on the server

param(
    [string]$RepositoryPath = (Split-Path $PSScriptRoot -Parent),
    [string]$Ref = 'HEAD',
    [string]$RunnerHost = 'root@srv1808980.hstgr.cloud',
    [string]$RunnerKey = 'C:/SourceCode/.worktrees/ci/hostinger_key',
    [string]$RunnerWork = '/srv/klacks-ci/work/auditus-release',
    [string]$RunnerLock = '/srv/klacks-ci/heavy.lock',
    [string]$ServerHost = 'root@5.222.34.170',
    [string]$ServerKey = 'C:/SourceCode/Hetzner/auditus_server_2026-12-04',
    [string]$LocalReleases = (Join-Path $HOME 'CogiArt.Auditus.Releases'),
    [string]$SmRepository = 'CogiArt/CogiArt.Auditus',
    [switch]$SkipInstall,
    [switch]$HideSetupLink
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Git for Windows' OpenSSH reads key files whatever their Windows ACL; the Windows OpenSSH refuses keys that other local users can read.
$gitSshFolder = Join-Path $env:ProgramFiles 'Git\usr\bin'
$ssh = if (Test-Path (Join-Path $gitSshFolder 'ssh.exe')) { Join-Path $gitSshFolder 'ssh.exe' } else { 'ssh' }
$scp = if (Test-Path (Join-Path $gitSshFolder 'scp.exe')) { Join-Path $gitSshFolder 'scp.exe' } else { 'scp' }

$sshOptions = @('-o', 'BatchMode=yes', '-o', 'ServerAliveInterval=30')

function Invoke-Remote([string]$Target, [string]$Key, [string]$Command) {
    & $ssh @sshOptions -i $Key $Target $Command
}

# scp is always called inside $LocalReleases with bare file names: a Windows path with a drive letter would be read as a host name.
function Copy-ToRemote([string]$Target, [string]$Key, [string[]]$FileNames, [string]$Folder) {
    & $scp @sshOptions -q -i $Key -- @FileNames "${Target}:$Folder/"
}

$commit = (& git -C $RepositoryPath rev-parse --verify "$Ref^{commit}").Trim()
$dirty = & git -C $RepositoryPath status --porcelain --untracked-files=no
if ($Ref -eq 'HEAD' -and $dirty) {
    Write-Warning 'The working copy has uncommitted changes; they are NOT part of the release (only commits are bundled).'
}
Write-Host "Building commit $commit"

New-Item -ItemType Directory -Force -Path $LocalReleases | Out-Null
$bundle = Join-Path $LocalReleases 'auditus.bundle'
$buildScript = Join-Path $LocalReleases 'build-release.sh'
$smFolder = Join-Path $LocalReleases 'auditus-sm'
$smBinary = Join-Path $LocalReleases 'auditus-sm-bin'
$smNotices = Join-Path $LocalReleases 'auditus-sm-notices.txt'
$commonBundle = Join-Path $LocalReleases 'cogiart-common.bundle'
$commonPath = 'common/CogiArt.Common'
$transient = @($bundle, $buildScript, $smBinary, $smNotices, $smFolder, $commonBundle)

Push-Location $LocalReleases
try {
    $branch = "release-$($commit.Substring(0, 10))"
    & git -C $RepositoryPath branch -f $branch $commit | Out-Null
    try {
        & git -C $RepositoryPath bundle create $bundle $branch 2>$null | Out-Null
    }
    finally {
        & git -C $RepositoryPath branch -D $branch | Out-Null
    }

    # build-release.sh comes from the commit that is built, so the script, its pins and the source belong together.
    $scriptLines = & git -C $RepositoryPath show "${commit}:deploy/build-release.sh"
    [IO.File]::WriteAllText($buildScript, (($scriptLines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))
    $sendFiles = @('auditus.bundle', 'build-release.sh')
    $buildArguments = "$RunnerWork $RunnerWork/in/auditus.bundle $commit"

    # The Signal helper comes prebuilt from the sm-build release (a draft is enough) named in deploy/auditus-sm.pin of this commit;
    # a commit from before that pin builds as before, without it.
    if (& git -C $RepositoryPath ls-tree --name-only $commit deploy/auditus-sm.pin) {
        $smPin = @{}
        & git -C $RepositoryPath show "${commit}:deploy/auditus-sm.pin" | ForEach-Object {
            $fields = $_.Trim() -split '\s+'
            if ($fields.Count -eq 2) {
                if ($smPin.ContainsKey($fields[0])) { throw "deploy/auditus-sm.pin names $($fields[0]) twice." }
                $smPin[$fields[0]] = $fields[1]
            }
        }
        if ($smPin['tag'] -cnotmatch '^auditus-sm-v\d{4}\.\d{2}\.\d+$' -or $smPin['sha256'] -cnotmatch '^[0-9a-f]{64}$' -or
            $smPin['notices-sha256'] -cnotmatch '^[0-9a-f]{64}$') {
            throw 'deploy/auditus-sm.pin needs tag, sha256 and notices-sha256.'
        }
        Remove-Item -LiteralPath $smFolder -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path $smFolder | Out-Null
        $smFiles = [ordered]@{ 'auditus-sm-linux-amd64' = $smPin['sha256']; 'THIRD-PARTY-NOTICES.txt' = $smPin['notices-sha256'] }
        foreach ($name in $smFiles.Keys) {
            & gh release download $smPin['tag'] --repo $SmRepository --pattern $name --dir $smFolder
            $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $smFolder $name)).Hash.ToLowerInvariant()
            if ($hash -cne $smFiles[$name]) { throw "$name of $($smPin['tag']) differs from deploy/auditus-sm.pin." }
        }
        Copy-Item -LiteralPath (Join-Path $smFolder 'auditus-sm-linux-amd64') -Destination $smBinary -Force
        Copy-Item -LiteralPath (Join-Path $smFolder 'THIRD-PARTY-NOTICES.txt') -Destination $smNotices -Force
        $sendFiles += @('auditus-sm-bin', 'auditus-sm-notices.txt')
        $buildArguments += " $RunnerWork/in/auditus-sm-bin $RunnerWork/in/auditus-sm-notices.txt"
    }

    # The CogiArt.Common library: the gitlink of the built commit is the pin. A commit from before the submodule builds as before.
    $commonCommit = ''
    $commonEntry = & git -C $RepositoryPath ls-tree $commit $commonPath
    if ($commonEntry) {
        $commonFields = "$commonEntry".Trim() -split '\s+'
        if ($commonFields.Count -ne 4 -or $commonFields[0] -cne '160000' -or $commonFields[1] -cne 'commit' -or $commonFields[2] -cnotmatch '^[0-9a-f]{40}$') {
            throw "$commonPath in $commit is no submodule gitlink."
        }
        if ($buildArguments -notmatch 'auditus-sm-bin') { throw "$commit pins $commonPath but has no deploy/auditus-sm.pin." }
        $commonCommit = $commonFields[2]
        $commonRepository = Join-Path $RepositoryPath $commonPath
        if (-not (Test-Path -LiteralPath (Join-Path $commonRepository '.git'))) {
            throw "$commonPath is not initialised. Run: git -C $RepositoryPath submodule update --init"
        }
        $commonHasCommit = $true
        try { & git -C $commonRepository cat-file -e "$commonCommit^{commit}" 2>$null } catch { $commonHasCommit = $false }
        if (-not $commonHasCommit) {
            throw "$commonPath does not hold the pinned commit $commonCommit. Run: git -C $RepositoryPath submodule update --init"
        }
        $commonBranch = "release-common-$($commonCommit.Substring(0, 10))"
        & git -C $commonRepository branch -f $commonBranch $commonCommit | Out-Null
        try {
            & git -C $commonRepository bundle create $commonBundle $commonBranch 2>$null | Out-Null
        }
        finally {
            & git -C $commonRepository branch -D $commonBranch | Out-Null
        }
        $sendFiles += 'cogiart-common.bundle'
        $buildArguments += " $RunnerWork/in/cogiart-common.bundle"
        Write-Host "CogiArt.Common $commonCommit"
    }

    Invoke-Remote $RunnerHost $RunnerKey "mkdir -p $RunnerWork/in"
    Copy-ToRemote $RunnerHost $RunnerKey $sendFiles "$RunnerWork/in"
    $buildOutput = Invoke-Remote $RunnerHost $RunnerKey "flock -o $RunnerLock bash $RunnerWork/in/build-release.sh $buildArguments"
    $buildOutput | Where-Object { $_ -notmatch '^RELEASE_FILE=' } | ForEach-Object { Write-Host $_ }
    $remoteArchive = ($buildOutput | Where-Object { $_ -match '^RELEASE_FILE=' } | Select-Object -Last 1) -replace '^RELEASE_FILE=', ''
    if (-not $remoteArchive) { throw 'The runner reported no release file.' }

    $archiveName = Split-Path $remoteArchive -Leaf
    if ($archiveName -cnotmatch '^auditus-\d{8}-\d{6}-[0-9a-f]{10}\.tar\.gz$' -or $remoteArchive -cne "$RunnerWork/out/$archiveName") {
        throw 'The runner reported an unexpected release file name.'
    }
    if (-not $archiveName.EndsWith("-$($commit.Substring(0, 10)).tar.gz", [StringComparison]::Ordinal)) {
        throw 'The release file of the runner names another commit.'
    }
    & $scp @sshOptions -q -i $RunnerKey -- "${RunnerHost}:$remoteArchive" "${RunnerHost}:$remoteArchive.sha256" .
    $localArchive = Join-Path $LocalReleases $archiveName
    $expected = ((Get-Content "$localArchive.sha256" -Raw).Trim() -split '\s+')[0]
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $localArchive).Hash.ToLowerInvariant()
    if ($expected -ne $actual) { throw "SHA-256 of $archiveName differs after the download from the runner." }
    $releaseFacts = & (Join-Path $env:SystemRoot 'System32\tar.exe') -xOzf $archiveName "$($archiveName -replace '\.tar\.gz$', '')/RELEASE"
    $builtCommit = ($releaseFacts | Where-Object { $_ -match '^commit ' } | Select-Object -First 1) -replace '^commit ', ''
    if ($builtCommit -cne $commit) { throw 'RELEASE in the archive names another commit than the one that was sent to the runner.' }
    $builtCommon = ($releaseFacts | Where-Object { $_ -match '^common ' } | Select-Object -First 1) -replace '^common ', ''
    if ("$builtCommon" -cne $commonCommit) { throw 'RELEASE in the archive names another CogiArt.Common commit than the gitlink of the built commit.' }
    Write-Host "Release archive: $localArchive"

    if (-not $SkipInstall) {
        Invoke-Remote $ServerHost $ServerKey 'install -d -m 0700 /root/auditus-incoming'
        Copy-ToRemote $ServerHost $ServerKey @($archiveName, "$archiveName.sha256") '/root/auditus-incoming'
        $hideLink = if ($HideSetupLink) { 'AUDITUS_HIDE_SETUP_LINK=1 ' } else { '' }
        Invoke-Remote $ServerHost $ServerKey "$hideLink/usr/local/sbin/auditus-install-release /root/auditus-incoming/$archiveName"
    }
}
finally {
    Pop-Location
    Remove-Item -LiteralPath $transient -Recurse -Force -ErrorAction SilentlyContinue
}

Get-ChildItem -LiteralPath $LocalReleases -Filter 'auditus-*.tar.gz' | Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 3 | ForEach-Object { Remove-Item -LiteralPath $_.FullName, "$($_.FullName).sha256" -Force -ErrorAction SilentlyContinue }
