# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: checks a fresh installation. The three services run under their accounts, /health answers "Healthy", the secrets folder
# grants rights only to SYSTEM, the Administrators and the API's service account, the admin folder only to SYSTEM and the
# Administrators, and the database role of the API exists and is no superuser. Throws on the first difference.
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'AuditusInstallCommon.ps1')

$HealthyAnswer = 'Healthy'
$NotSuperuser = 'f'

function Assert-OnlyGranted([string]$Path, [string[]]$AllowedSids) {
    $granted = @((Get-Acl -LiteralPath $Path).GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]) |
        ForEach-Object { $_.IdentityReference.Value })
    $foreign = @($granted | Where-Object { $AllowedSids -notcontains $_ })
    if ($foreign.Count -gt 0) { throw "$Path grants rights to $($foreign -join ', ')." }
}

$layout = Get-AuditusLayout
$accounts = @{
    $AuditusPostgresServiceName = $AuditusNetworkServiceAccount
    $AuditusSttServiceName = "NT SERVICE\$AuditusSttServiceName"
    $AuditusApiServiceName = "NT SERVICE\$AuditusApiServiceName"
}
foreach ($name in $accounts.Keys) {
    $service = Get-CimInstance Win32_Service -Filter "Name='$name'"
    if (-not $service -or $service.State -ne 'Running') { throw "Service $name is not running." }
    if ($service.StartName -ne $accounts[$name]) { throw "Service $name runs as $($service.StartName), expected $($accounts[$name])." }
}

$health = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusHealthUrl)
if ($health.StatusCode -ne 200 -or $health.Content -ne $HealthyAnswer) { throw "/health answered $($health.StatusCode) $($health.Content)." }

Assert-OnlyGranted $layout.Secrets @($AuditusLocalSystemSid, $AuditusAdministratorsSid, (Get-AuditusServiceSid $AuditusApiServiceName))
Assert-OnlyGranted $layout.Admin @($AuditusLocalSystemSid, $AuditusAdministratorsSid)

$env:PGPASSWORD = [System.IO.File]::ReadAllText($layout.SuperUserSecret)
try {
    $superuser = & (Join-Path $layout.PostgresBin 'psql.exe') -h $AuditusLoopbackAddress -p (Get-AuditusClusterPort $layout.PgData) -U $AuditusSuperUser `
        -d postgres -w -tAc "SELECT rolsuper FROM pg_roles WHERE rolname = '$AuditusDatabaseUser'"
}
finally {
    Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue
}
if ("$superuser".Trim() -ne $NotSuperuser) { throw "The role $AuditusDatabaseUser must exist and be no superuser (rolsuper: '$superuser')." }
Write-Host 'The installation passed every check.'
