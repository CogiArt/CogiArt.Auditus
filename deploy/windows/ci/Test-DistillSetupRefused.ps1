# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: a setup that must not run ends silently with the expected exit code and leaves nothing behind: no program folder, no setup
# folder, no uninstall entry, no service. Two cases of the gate:
#   -ExpectedExitCode 1                  the x64 setup on ARM64 Windows (spec section 4), refused at the start
#   -ExpectedExitCode 7 -HoldPort 5080   another program (this script, through a TcpListener on 127.0.0.1) holds the API port: the
#                                        setup stops in its check before any change and names the program in its log
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [Parameter(Mandatory = $true)][string]$LogPath,
    [Parameter(Mandatory = $true)][int]$ExpectedExitCode,
    [int]$HoldPort = 0
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillSetupCi.ps1')

$RefusalTimeoutSeconds = 300
$StoppedMarker = 'Setup stopped before any change'

$listener = $null
if ($HoldPort -gt 0) {
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Parse($DistillLoopbackAddress), $HoldPort)
    $listener.Start()
    Write-Host "Holding port $HoldPort in process $PID."
}
try {
    $exitCode = Invoke-DistillCiProcess (Resolve-Path -LiteralPath $SetupPath).Path @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$LogPath") $RefusalTimeoutSeconds
}
finally {
    if ($listener) { $listener.Stop() }
}
Get-Content -LiteralPath $LogPath -Tail 20 -ErrorAction SilentlyContinue
if ($exitCode -ne $ExpectedExitCode) { throw "The setup ended with exit code $exitCode, expected $ExpectedExitCode." }
if ($HoldPort -gt 0) {
    $stopped = Select-String -LiteralPath $LogPath -Pattern $StoppedMarker -SimpleMatch | Select-Object -First 1
    if (-not $stopped -or $stopped.Line -notmatch "\b$HoldPort\b" -or $stopped.Line -notmatch "\b$PID\b") {
        throw "The setup log does not name port $HoldPort and process $PID as the reason."
    }
}
if (Test-Path -LiteralPath (Get-DistillLayout).ProgramRoot) { throw 'The refused setup created the program folder.' }
if (Test-Path -LiteralPath (Get-DistillCiSetupFolder)) { throw 'The refused setup created the setup folder.' }
if (Test-Path -LiteralPath (Get-DistillCiUninstallKey)) { throw 'The refused setup registered Distill.' }
foreach ($name in $DistillServiceNames) { if (Get-Service -Name $name -ErrorAction SilentlyContinue) { throw "The refused setup registered $name." } }
Write-Host "The setup refused (exit code $exitCode) and changed nothing."
