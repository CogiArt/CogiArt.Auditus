# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Check of the setup (installer\Auditus.iss) before it changes anything: may Auditus take its ports 5080 (API) and 5095 (speech)?
# A port is fine when it is free or held by Auditus itself (Get-AuditusPortProblem). Writes one line per problem to -ResultPath, which
# the setup turns into its own message in the language of the setup:
#   in-use|<port>|<process id>|<process name>     another program listens on the port
#   reserved|<port>                               Windows refuses to bind the port (e.g. a Hyper-V or WSL excluded range)
# The exit code says the kind of the first line, so the setup never reads the words: $AuditusCheckPassed (both ports can be used, empty
# result file), $AuditusCheckFound (in use), $AuditusCheckReservedPort (reserved), $AuditusCheckFailed (the check itself failed; the
# reason is the only line). Reads only; changes nothing.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$ResultPath)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'

$InUseKind = 'in-use'
$ReservedKind = 'reserved'
# The exit code of a failure before AuditusInstallCommon.ps1 is loaded; equal to $AuditusCheckFailed (guard test).
$LoadFailedExitCode = 2

try {
    . (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')
}
catch {
    try { [System.IO.File]::WriteAllText($ResultPath, $_.Exception.Message, (New-Object System.Text.ASCIIEncoding)) } catch { }
    exit $LoadFailedExitCode
}

try {
    $programRoot = Get-AuditusProgramRoot
    $lines = @()
    $exitCode = $AuditusCheckPassed
    foreach ($check in @(@($AuditusHttpPort, $AuditusApiServiceName), @($AuditusSttPort, $AuditusSttServiceName))) {
        $problem = Get-AuditusPortProblem $check[0] $check[1] $programRoot
        if (-not $problem) { continue }
        if ($problem.Reserved) {
            $lines += (@($ReservedKind, $problem.Port) -join $AuditusCheckFieldSeparator)
            $kindCode = $AuditusCheckReservedPort
        }
        else {
            $name = ($problem.Name -replace '[|\r\n]', '_')
            $lines += (@($InUseKind, $problem.Port, $problem.Id, $name) -join $AuditusCheckFieldSeparator)
            $kindCode = $AuditusCheckFound
        }
        if ($exitCode -eq $AuditusCheckPassed) { $exitCode = $kindCode }
    }
    [System.IO.File]::WriteAllLines($ResultPath, [string[]]$lines, (New-Object System.Text.ASCIIEncoding))
    exit $exitCode
}
catch {
    try { [System.IO.File]::WriteAllText($ResultPath, $_.Exception.Message, (New-Object System.Text.ASCIIEncoding)) } catch { }
    exit $AuditusCheckFailed
}
