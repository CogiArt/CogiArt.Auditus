# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Forgotten Auditus password: removes the one owner account directly in the database, so that the first-start setup appears again
# (in the browser and in smoke-setup.ps1). Local access to this machine's database is the proof of ownership. Mailboxes, notes,
# bulk and failed messages, LLM providers with their keys and all settings stay untouched; every open session ends at once, because
# the session rows (owner_session) and the MCP tokens belong to the owner row and are deleted with it. The authenticator (its secret
# and last step are columns of the owner row) the recovery codes (owner_recovery_code) and the passkeys (owner_passkey), which both belong to the owner row, go
# with it too, so every way in is reset and the setup sets up a new authenticator. In the same transaction every lock
# of the sign-in brake is lifted (auth_throttle is emptied) and one row "SignInReset" is written to the sign-in log (sign_in_event,
# which stays otherwise). The statements go to psql in one -c call and so run as one transaction, which first locks the MCP token table and the owner row (the order the API
# keeps too). Every connected app (app_link_client) is disconnected: a waiting link code is deleted, then by a second statement
# every active link is marked revoked, so the app is told and a code exchanged at the same moment does not survive. Every paired browser
# extension (vault_device) is revoked and a waiting pairing code cleared. The emergency links end; the connection to the app that
# handles the sign-in stays, and that app is told that its sessions here ended. The connection string is read from the user secrets of the Api project
# (ConnectionStrings:Default) and never printed; its password reaches psql only through PGPASSWORD for each single call. Every
# database other than "auditus" is refused. While another app handles the sign-in of this installation (owner_account.own_door_mark has
# the value "at-house") the owner row stays: password, authenticator and recovery codes are reset there, while the sessions,
# passkeys, MCP tokens, announced changes, locks, app connections and paired browser extensions end. Any other value refuses and changes nothing.
#
# -Pruefen: only check the connection and whether an owner exists; change nothing.

param([switch]$Pruefen)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AuditusApi.ps1')

$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'CogiArt.Auditus.Api'
$connectionStringKey = 'ConnectionStrings:Default'
$allowedDatabase = 'auditus'
$defaultHost = 'localhost'
$defaultPort = '5432'
$psqlSearchPatterns = @('C:\PostgreSQL\*\bin\psql.exe', 'C:\Program Files\PostgreSQL\*\bin\psql.exe')
$countSql = 'SELECT count(*) FROM owner_account;'
$elsewhereSql = 'SELECT count(*) FROM owner_account WHERE own_door_mark IS NOT NULL AND own_door_mark <> ''at-house'';'
$atHouseSql = 'SELECT count(*) FROM owner_account WHERE own_door_mark = ''at-house'';'
$signInResetKind = 10
$succeededOutcome = 0
$unknownPlatform = 0
$otherBrowser = 0
$deleteSql = "LOCK TABLE mcp_access_token IN SHARE ROW EXCLUSIVE MODE; " +
    "SELECT id FROM owner_account FOR UPDATE; " +
    "DO 'BEGIN IF EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark IS NOT NULL AND own_door_mark <> ''at-house'') THEN RAISE EXCEPTION ''sign-in elsewhere''; END IF; END'; " +
    "WITH ended AS (DELETE FROM app_sign_in_session RETURNING link_id, attempt_id, kind, protected_reference) " +
    "INSERT INTO app_sign_in_sign_off (id, link_id, attempt_id, kind, protected_reference, created_utc) " +
    "SELECT gen_random_uuid(), link_id, attempt_id, kind, protected_reference, now() FROM ended; " +
    "UPDATE emergency_link SET invalidated_utc = now() WHERE invalidated_utc IS NULL; " +
    "DELETE FROM app_link_client WHERE state = 'Waiting'; " +
    "UPDATE channel_vault SET pairing_code_hash = NULL, pairing_code_expires_utc = NULL, pairing_code_failures = 0, updated_utc = now() WHERE pairing_code_hash IS NOT NULL; " +
    "UPDATE vault_device SET revoked_utc = now() WHERE revoked_utc IS NULL; " +
    "UPDATE owner_account SET credential_version = credential_version + 1 WHERE own_door_mark = 'at-house'; " +
    "DELETE FROM owner_session WHERE EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark = 'at-house'); " +
    "DELETE FROM owner_passkey WHERE EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark = 'at-house'); " +
    "DELETE FROM mcp_access_token WHERE EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark = 'at-house'); " +
    "DELETE FROM pending_security_change WHERE EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark = 'at-house'); " +
    "DELETE FROM sign_in_cancel_notice WHERE EXISTS (SELECT 1 FROM owner_account WHERE own_door_mark = 'at-house'); " +
    "WITH removed AS (DELETE FROM owner_account WHERE own_door_mark IS NULL RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1), " +
    "disconnected AS (UPDATE app_link_client SET state = 'Revoked', revoked_utc = now() WHERE state = 'Active' RETURNING 1), " +
    "logged AS (INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser) " +
    "VALUES (gen_random_uuid(), now(), $signInResetKind, $succeededOutcome, $unknownPlatform, $otherBrowser) RETURNING 1) " +
    "SELECT count(*) FROM removed;"
$hostKeys = @('Host', 'Server')
$portKeys = @('Port')
$databaseKeys = @('Database')
$userKeys = @('Username', 'User ID', 'User Name', 'UserId')
$passwordKeys = @('Password')

function Get-AuditusConnectionString {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Stop-AuditusScript 'Das Programm "dotnet" wurde nicht gefunden. Installiere das .NET 10 SDK und öffne danach ein neues PowerShell-Fenster.'
    }
    $lines = & dotnet user-secrets list --json --project $projectPath 2>$null
    if ($LASTEXITCODE -ne 0) {
        Stop-AuditusScript 'Die gespeicherten Einstellungen (User Secrets) des Api-Projekts konnten nicht gelesen werden.'
    }
    $json = (($lines | Where-Object { $_ -notmatch '^\s*//' }) -join "`n").Trim()
    $secrets = if ($json.StartsWith('{')) { ConvertFrom-Json -InputObject $json -AsHashtable } else { @{} }
    if (-not $secrets.ContainsKey($connectionStringKey) -or [string]::IsNullOrWhiteSpace([string]$secrets[$connectionStringKey])) {
        Stop-AuditusScript "In den User Secrets des Api-Projekts ist keine Datenbank-Verbindung eingetragen ($connectionStringKey)."
    }
    return [string]$secrets[$connectionStringKey]
}

function Get-ConnectionPart {
    param([Parameter(Mandatory)][System.Data.Common.DbConnectionStringBuilder]$Builder, [Parameter(Mandatory)][string[]]$Keys)
    foreach ($key in $Keys) {
        $value = $null
        if ($Builder.TryGetValue($key, [ref]$value) -and -not [string]::IsNullOrWhiteSpace([string]$value)) { return [string]$value }
    }
    return $null
}

function Find-Psql {
    $command = Get-Command psql.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($pattern in $psqlSearchPatterns) {
        $found = Get-ChildItem -Path $pattern -ErrorAction SilentlyContinue |
            Sort-Object { [int]($_.Directory.Parent.Name -replace '\D', '') } -Descending |
            Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return $null
}

function Invoke-OwnerSql {
    param([Parameter(Mandatory)][string]$Sql)
    $previous = $env:PGPASSWORD
    $env:PGPASSWORD = $script:dbPassword
    try {
        $output = & $script:psql -h $script:dbHost -p $script:dbPort -U $script:dbUser -d $script:dbName -w -v ON_ERROR_STOP=1 -tAq -c $Sql 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        $number = 0
        if ([int]::TryParse((@($output) | Select-Object -Last 1).Trim(), [ref]$number)) { return $number }
        return $null
    }
    finally {
        $env:PGPASSWORD = $previous
    }
}

Write-Host ''
Write-Host '=== Auditus: Passwort zurücksetzen ===' -ForegroundColor Cyan
Write-Host 'Dieses Skript entfernt das Auditus-Konto, also dein Auditus-Passwort, die Authenticator-App-Verbindung und die Wiederherstellungscodes, direkt in der Datenbank «auditus».'
Write-Host 'Danach verlangt Auditus beim nächsten Öffnen im Browser oder in smoke-setup.ps1, dass du ein neues Passwort festlegst.'
Write-Host 'Unverändert bleiben: deine Postfächer, alle Notizen, die abgelegten und aufgegebenen Mails, die KI-Anbieter mit ihren Schlüsseln und alle Einstellungen; nur Farbschema und Sprache der Oberfläche übernimmt die nächste Anmeldung aus dem Browser, in dem du dich anmeldest.'
Write-Host 'Wer gerade angemeldet ist (Browser, Skripte), ist danach sofort abgemeldet, und alle Anmeldesperren nach falschen Passwörtern sind aufgehoben. Gekoppelte Browser-Erweiterungen koppelst du danach neu.'
Write-Host 'Du darfst das, weil du Zugriff auf die Datenbank dieses Rechners hast; genau das ist hier der Nachweis, dass Auditus dir gehört.'
Write-Host ''

$builder = [System.Data.Common.DbConnectionStringBuilder]::new()
$connectionString = Get-AuditusConnectionString
try {
    $builder.set_ConnectionString($connectionString)
}
catch {
    Stop-AuditusScript 'Die eingetragene Datenbank-Verbindung (User Secrets) ist nicht lesbar. Es wurde nichts geändert.'
}
$connectionString = $null
$script:dbName = Get-ConnectionPart $builder $databaseKeys
$script:dbHost = (Get-ConnectionPart $builder $hostKeys) ?? $defaultHost
$script:dbPort = (Get-ConnectionPart $builder $portKeys) ?? $defaultPort
$script:dbUser = Get-ConnectionPart $builder $userKeys
$script:dbPassword = Get-ConnectionPart $builder $passwordKeys
$builder.Clear()
$builder = $null

if ($script:dbName -cne $allowedDatabase) {
    Stop-AuditusScript ("Die eingetragene Datenbank heisst nicht «{0}». Dieses Skript ändert nur die Datenbank «{0}» und bricht deshalb ab; es wurde nichts geändert." -f $allowedDatabase)
}
if (-not $script:dbUser) {
    Stop-AuditusScript 'In der Datenbank-Verbindung fehlt der Benutzername. Es wurde nichts geändert.'
}

$script:psql = Find-Psql
if (-not $script:psql) {
    Stop-AuditusScript 'Das Programm psql.exe (gehört zu PostgreSQL) wurde nicht gefunden. Es liegt meist unter C:\PostgreSQL\<Version>\bin. Es wurde nichts geändert.'
}

$count = Invoke-OwnerSql $countSql
if ($null -eq $count) {
    Stop-AuditusScript ("Die Datenbank «auditus» auf {0}, Port {1}, war nicht erreichbar, oder die Tabelle für das Konto fehlt noch. Läuft PostgreSQL? Fehlt die Tabelle, starte die Auditus-API einmal mit start-auditus.ps1; sie richtet die Datenbank beim Start ein. Es wurde nichts geändert." -f $script:dbHost, $script:dbPort)
}
if ($count -eq 0) {
    Write-Host 'Es gibt im Moment kein Auditus-Passwort. Du kannst gleich ein neues festlegen: im Browser oder mit smoke-setup.ps1.' -ForegroundColor Green
    exit 0
}
$elsewhere = Invoke-OwnerSql $elsewhereSql
if ($null -eq $elsewhere) {
    Stop-AuditusScript 'Die Datenbank liess sich nicht prüfen. Starte die Auditus-API einmal mit start-auditus.ps1 und versuche es noch einmal. Es wurde nichts geändert.'
}
if ($elsewhere -gt 0) {
    Stop-AuditusScript 'Die Anmeldung für diese Installation übernimmt eine andere App oder wird gerade dorthin umgestellt; hier lässt sie sich nicht zurücksetzen. Es wurde nichts geändert.'
}
$atHouse = Invoke-OwnerSql $atHouseSql
if ($null -eq $atHouse) {
    Stop-AuditusScript 'Die Datenbank liess sich nicht prüfen. Es wurde nichts geändert.'
}
$question = 'Das Auditus-Passwort jetzt zurücksetzen?'
if ($atHouse -gt 0) {
    Write-Host 'Die Anmeldung übernimmt eine andere App: Passwort und Authenticator-App setzt du dort zurück. Hier lassen sich nur alle Anmeldungen, Passkeys, MCP-Token, App-Verbindungen und gekoppelten Browser-Erweiterungen beenden.' -ForegroundColor Yellow
    $question = 'Alle Anmeldungen, Passkeys, MCP-Token, App-Verbindungen und Browser-Erweiterungen jetzt beenden?'
}
if ($Pruefen) {
    Write-Host 'Prüfung: Die Verbindung klappt, und es gibt ein Auditus-Konto. Es wurde nichts geändert (Schalter -Pruefen).' -ForegroundColor Green
    exit 0
}
if (-not (Read-AuditusYesNo $question $false)) {
    Write-Host 'Abgebrochen. Es wurde nichts geändert.' -ForegroundColor Yellow
    exit 0
}

$removed = Invoke-OwnerSql $deleteSql
$script:dbPassword = $null
if ($null -eq $removed) {
    Stop-AuditusScript 'Das Zurücksetzen hat nicht geklappt; es wurde nichts geändert. Versuche es noch einmal; läuft PostgreSQL?'
}
if ($removed -eq 0) {
    Write-Host 'Erledigt: Alle Anmeldungen, Passkeys, MCP-Token, Ankündigungen und Sperren sind beendet, verbundene Apps und gekoppelte Browser-Erweiterungen getrennt.' -ForegroundColor Green
    Write-Host 'Passwort und Authenticator-App setzt du in der App zurück, die die Anmeldung übernimmt.'
    exit 0
}
Write-Host 'Erledigt: Das Auditus-Passwort, die Authenticator-App-Verbindung und die Wiederherstellungscodes sind entfernt.' -ForegroundColor Green
Write-Host 'Verbundene Apps und gekoppelte Browser-Erweiterungen wurden getrennt. Nach einer Übernahme auch die Schlüssel bei den Anbietern ersetzen.' -ForegroundColor Yellow
Write-Host 'Den alten Eintrag «Auditus» in deiner Authenticator-App kannst du löschen; er gilt nicht mehr.'
Write-Host 'Als Nächstes: Öffne Auditus im Browser oder starte smoke-setup.ps1 und lege ein neues Passwort fest (12 bis 128 Zeichen).'
Write-Host 'Die API musst du dafür nicht neu starten.'
Write-Host 'Alle Einstellungen bleiben. Prüfe nach der Einrichtung, was ein Fremder geändert haben könnte: den Empfänger der Benachrichtigungen (Einstellungen, «Benachrichtigungen»), die KI-Anbieter und ihre Adressen (Einstellungen, «KI»), die Konten und die MCP-Einstellungen.' -ForegroundColor Yellow
