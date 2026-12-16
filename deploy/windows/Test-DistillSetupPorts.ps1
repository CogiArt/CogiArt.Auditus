# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Check of the setup (installer\Distill.iss) before it changes anything: may Distill take its ports 5080 (API) and 5095 (speech)?
# A port is fine when it is free or held by Distill itself (Get-DistillPortProblem). Writes one line per problem to -ResultPath, which
# the setup turns into its own message in the language of the setup:
#   in-use|<port>|<process id>|<process name>     another program listens on the port
#   reserved|<port>                               Windows refuses to bind the port (e.g. a Hyper-V or WSL excluded range)
# Exit code 0 = both ports can be used (empty result file), 1 = at least one problem (lines in the result file), 2 = the check itself
# failed (the reason is the only line). Reads only; changes nothing.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$ResultPath)

$ErrorActionPreference = 'Stop'

$ExitFree = 0
$ExitProblem = 1
$ExitFailed = 2
$FieldSeparator = '|'

try {
    . (Join-Path $PSScriptRoot 'DistillInstallCommon.ps1')
    $programRoot = Get-DistillProgramRoot
    $lines = @()
    foreach ($check in @(@($DistillHttpPort, $DistillApiServiceName), @($DistillSttPort, $DistillSttServiceName))) {
        $problem = Get-DistillPortProblem $check[0] $check[1] $programRoot
        if (-not $problem) { continue }
        if ($problem.Reserved) {
            $lines += (@('reserved', $problem.Port) -join $FieldSeparator)
        }
        else {
            $name = ($problem.Name -replace '[|\r\n]', '_')
            $lines += (@('in-use', $problem.Port, $problem.Id, $name) -join $FieldSeparator)
        }
    }
    [System.IO.File]::WriteAllLines($ResultPath, [string[]]$lines, (New-Object System.Text.ASCIIEncoding))
    if ($lines.Count -gt 0) { exit $ExitProblem }
    exit $ExitFree
}
catch {
    try { [System.IO.File]::WriteAllText($ResultPath, $_.Exception.Message, (New-Object System.Text.ASCIIEncoding)) } catch { }
    exit $ExitFailed
}
