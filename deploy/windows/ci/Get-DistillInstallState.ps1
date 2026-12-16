# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: the state a re-install must keep, as JSON: the database port and the SHA-256 of every secret file, the superuser password
# file, the key ring certificate and the setup code file (a re-install keeps the open setup's code). Writes it to -OutputPath and never prints it (hashes of secrets stay out of the log).
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$OutputPath)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'DistillInstallCommon.ps1')

$layout = Get-DistillLayout
$state = [ordered]@{ Port = Get-DistillClusterPort $layout.PgData }
$files = @(Get-ChildItem -LiteralPath $layout.Secrets -File) + @(Get-ChildItem -LiteralPath $layout.Admin -File) + @(Get-Item -LiteralPath $layout.Certificate) +
    @(Get-Item -LiteralPath $layout.SetupCode)
foreach ($file in $files) { $state[$file.Name] = (Get-FileHash -LiteralPath $file.FullName).Hash }
$state | ConvertTo-Json | Set-Content -LiteralPath $OutputPath -Encoding Ascii
