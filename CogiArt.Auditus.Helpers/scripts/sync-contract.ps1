# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Copies the committed helper contract of CogiArt Auditus byte for byte and writes SOURCE, SHA256SUMS and GITBLOBS.
param([string]$Commit = '2364029120219edc6a2845f3a1c37a0f9fd84001',
      [string]$AuditusRepo = (Join-Path $PSScriptRoot '..\..'))
$ErrorActionPreference = 'Stop'
$target = Join-Path $PSScriptRoot '..\contract'
$staging = Join-Path ([IO.Path]::GetTempPath()) ("auditus-contract-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $staging | Out-Null
$archive = Join-Path $staging 'contract.tar'
git -C $AuditusRepo -c core.autocrlf=false -c core.eol=lf archive --format=tar -o $archive $Commit docs/helper-contract.md docs/helper-contract
if ($LASTEXITCODE) { throw 'git archive failed' }
tar -x -f $archive -C $staging
if ($LASTEXITCODE) { throw 'tar failed' }
$entries = git -C $AuditusRepo ls-tree -r $Commit docs/helper-contract.md docs/helper-contract
if ($LASTEXITCODE) { throw 'git ls-tree failed' }
$sums = @(); $blobs = @()
foreach ($e in $entries) {
  $meta, $f = $e -split "`t", 2
  $blob = ($meta -split ' ')[2]
  $rel = $f.Substring('docs/'.Length)
  $dest = Join-Path $target $rel
  New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
  Copy-Item -Force (Join-Path $staging $f) $dest
  if ((git hash-object --no-filters $dest) -ne $blob) { throw "copy of $f differs from Auditus' blob $blob" }
  $sums += "$((Get-FileHash $dest -Algorithm SHA256).Hash.ToLowerInvariant())  $($rel -replace '\\','/')"
  $blobs += "$blob  $($rel -replace '\\','/')"
}
Remove-Item -Recurse -Force $staging
Set-Content -NoNewline -Encoding ascii (Join-Path $target 'SOURCE') "$Commit`n"
Set-Content -NoNewline -Encoding ascii (Join-Path $target 'SHA256SUMS') ((($sums | Sort-Object { $_.Substring(66) }) -join "`n") + "`n")
Set-Content -NoNewline -Encoding ascii (Join-Path $target 'GITBLOBS') ((($blobs | Sort-Object { $_.Substring(42) }) -join "`n") + "`n")
