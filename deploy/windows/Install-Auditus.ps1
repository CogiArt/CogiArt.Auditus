# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Installs Auditus on a Windows PC from an (unsigned or signed) bundle folder of build-windows-bundle.ps1: PostgreSQL cluster and
# service, secrets, key ring certificate, version layout and the services of spec section 5 (CogiArtAuditusPostgres as
# NetworkService, CogiArtAuditus and CogiArtAuditusStt as virtual accounts NT SERVICE\<name>), then waits for /health on
# http://127.0.0.1:5080/. Modelled on Klacks.Api deploy/native/windows/Install-Klacks.ps1 (helpers copied into
# AuditusInstallCommon.ps1 with an origin note); it never downloads anything (Save-AuditusPayload.ps1 stages PostgreSQL and
# vc_redist beforehand).
#
# Re-running it with the same version is safe: the cluster, its port, the secrets and the key ring certificate are kept, the service
# settings are written again (the time zone follows the PC's current zone) and the running services are restarted so they take them.
# A different installed version is refused (switching versions is the updater's job, package P7); an installation of another
# architecture as well. Nothing is changed before every check has passed.
#
# Checks before any change: administrator; bundle (RELEASE, CogiArt.Auditus.Api.exe built for the rid in RELEASE, Klacks.Stt.exe);
# processor: an arm64 bundle needs an ARM64 PC, an x64 bundle refuses ARM64 (spec 4, unlike Klacks); .NET and ASP.NET Core runtime
# 10 at or above the minimum of RELEASE or -RuntimeMinimum (installing them is the setup's job, P4); port 5080 and 5095 are free or
# held by Auditus' own service; an existing cluster's major version matches the PostgreSQL binaries; a key ring with keys has its
# certificate.
#
# Layout:  <ProgramRoot>\versions\<x.y.z>\{app,stt}   <ProgramRoot>\current -> junction   <ProgramRoot>\pgsql\{bin,lib,share}
#          <DataRoot>\config\keyring-certificate.pfx   <DataRoot>\config\secrets\{ConnectionStrings__Default,
#          Security__KeyRingCertificatePassword}   <DataRoot>\{keyring,helpers,logs,backups,pgdata,stt-models}
#          <DataRoot>\setup\setup-code.txt   <ProgramRoot>\scripts\ (Open-Auditus.ps1, Reset-AuditusOwner.ps1, ... for later use)
# Rights (well-known and service SIDs, never account names): DataRoot SYSTEM/Administrators full, the API and Stt accounts may only
# open the folder itself; config and secrets: API read; keyring, helpers, logs: API modify; pgdata: SYSTEM/Administrators/
# NetworkService; stt-models: Stt modify; backups: SYSTEM/Administrators; ProgramRoot: SYSTEM/Administrators full, everyone signed in
# and the three service accounts read and run; setup: SYSTEM/Administrators full, API modify, read for -SetupReaderSid (default: the
# account that runs this script, unless that is no person's account, e.g. SYSTEM) and for every user an earlier run or Open-Auditus.ps1
# granted it. A re-run keeps only those read entries of user SIDs; it drops every other entry of the setup folder, deny entries
# included (Reset-AuditusOwner.ps1 -Reset drops the user entries too). The entries are inherited, so the code file the API renews
# (temporary file + rename) keeps them.
#
# First setup (spec section 6): the API runs with Auditus__Deployment__RequireSetupCode=true, so the first setup needs the one-time
# setup code even on 127.0.0.1 (which answers every user of the PC); the API writes it to <DataRoot>\setup\setup-code.txt and
# Open-Auditus.ps1 opens the setup with the code in the link.
#
# Example (elevated):
#   .\Install-Auditus.ps1 -BundleDirectory C:\pkg\auditus-1.0.0-win-x64 -PostgresDirectory C:\pkg\pgsql -VcRedistPath C:\pkg\vc_redist.x64.exe
#
# Windows PowerShell 5.1 compatible on purpose: it is the only PowerShell every Windows 10/11 machine has.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BundleDirectory,
    [Parameter(Mandatory = $true)][string]$PostgresDirectory,
    [string]$VcRedistPath = '',
    [string]$RuntimeMinimum = '',
    [int]$HealthTimeoutSeconds = 900,
    [string]$SetupReaderSid = ''
)

# Modules only from the machine's folders: an elevated script never loads a module of the calling user or of PowerShell 7.
$env:PSModulePath = [Environment]::GetEnvironmentVariable('PSModulePath', 'Machine')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AuditusInstallCommon.ps1')

$HealthPollSeconds = 5
$HealthRequestTimeoutSeconds = 10
$SttThreads = 2
$SttIdleUnloadSeconds = 300
$RetainedSecretBytes = 32
$PostgresTimeZone = 'UTC'
# sc.exe failure: the failure count resets after one day; restart after 1, 1 and 5 minutes.
$FailureResetSeconds = 86400
$FirstRestartDelayMilliseconds = 60000
$SecondRestartDelayMilliseconds = 60000
$LaterRestartDelayMilliseconds = 300000
$RestartOnErrorExitFlag = 1

function Assert-AuditusPortAvailable([int]$Port, [string]$ServiceName, [string]$ProgramRoot) {
    $problem = Get-AuditusPortProblem $Port $ServiceName $ProgramRoot
    if (-not $problem) { return }
    if ($problem.Reserved) {
        throw "Port $Port cannot be used on this PC (it may be reserved by Windows, e.g. by Hyper-V or WSL). Nothing was changed."
    }
    throw "Port $Port is used by $($problem.Name) (process $($problem.Id)). Auditus needs this port; stop or reconfigure that program and run the installation again. Nothing was changed."
}

function Register-AuditusService([string]$Name, [string]$Executable, [string]$DisplayName, [string]$Description, [string[]]$DependsOn,
    [string[]]$Environment) {
    if (-not (Get-Service -Name $Name -ErrorAction SilentlyContinue)) {
        Write-DistillStep "Registering service $Name"
        $arguments = @{ Name = $Name; BinaryPathName = "`"$Executable`""; DisplayName = $DisplayName; StartupType = 'Automatic' }
        # Windows PowerShell 5.1 does not bind an empty -DependsOn list (origin: Install-Klacks.ps1).
        if ($DependsOn.Count -gt 0) { $arguments['DependsOn'] = $DependsOn }
        New-Service @arguments | Out-Null
    }
    Invoke-AuditusNative 'sc.exe' @('config', $Name, 'binPath=', "`"$Executable`"", 'start=', 'auto') | Out-Null
    Invoke-AuditusNative 'sc.exe' @('description', $Name, $Description) | Out-Null
    Invoke-AuditusNative 'sc.exe' @('sidtype', $Name, 'unrestricted') | Out-Null
    Invoke-AuditusNative 'sc.exe' @('config', $Name, 'obj=', "NT SERVICE\$Name") | Out-Null
    Invoke-AuditusNative 'sc.exe' @('failure', $Name, 'reset=', "$FailureResetSeconds", 'actions=',
        "restart/$FirstRestartDelayMilliseconds/restart/$SecondRestartDelayMilliseconds/restart/$LaterRestartDelayMilliseconds") | Out-Null
    # Also recover when the service reports itself stopped with an error code, not only after a crash.
    Invoke-AuditusNative 'sc.exe' @('failureflag', $Name, "$RestartOnErrorExitFlag") | Out-Null
    $key = "HKLM:\SYSTEM\CurrentControlSet\Services\$Name"
    New-ItemProperty -Path $key -Name 'Environment' -PropertyType MultiString -Value $Environment -Force | Out-Null
}

function Wait-AuditusHealthy([int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ((Get-Service -Name $AuditusApiServiceName).Status -eq 'Stopped') {
            throw "Service $AuditusApiServiceName stopped during start-up; see the Application event log (source $AuditusApiEventSource)."
        }
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri (Get-AuditusHealthUrl) -TimeoutSec $HealthRequestTimeoutSeconds
            if ($response.StatusCode -eq 200) { return $true }
        }
        catch { }
        Start-Sleep -Seconds $HealthPollSeconds
    }
    return $false
}

# --- 0. Checks (nothing is changed before all of them pass) ---------------------------------------------------------
if (-not (Test-AuditusAdministrator)) { throw 'Run the Auditus installation as administrator.' }
if ($SetupReaderSid) {
    if (-not (Test-AuditusUserAccount $SetupReaderSid)) { throw "-SetupReaderSid '$SetupReaderSid' is not the SID of a user account. Nothing was changed." }
}
else {
    $installingSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    if (Test-AuditusUserAccount $installingSid) { $SetupReaderSid = $installingSid }
}

$layout = Get-AuditusLayout
$programRoot = $layout.ProgramRoot
$dataRoot = $layout.DataRoot
$bundle = [System.IO.Path]::GetFullPath($BundleDirectory)
$release = Read-AuditusRelease (Join-Path $bundle $AuditusReleaseFileName)
$version = $release.Version
$rid = $release.Rid
foreach ($required in @($AuditusApiExecutable, $AuditusSttExecutable)) {
    if (-not (Test-Path -LiteralPath (Join-Path $bundle $required))) { throw "The bundle $bundle has no $required." }
}
if ((Get-AuditusPeRid (Join-Path $bundle $AuditusApiExecutable)) -ne $rid) { throw "$AuditusApiExecutable in the bundle is not built for $rid." }
Write-DistillStep "Auditus $version for $rid"

$processorRid = Get-AuditusProcessorRid
if ($processorRid -ne $rid) {
    throw "This Auditus package is built for $rid, but this PC's processor is $processorRid. Use the package for $processorRid. Nothing was changed."
}

$dotnetRoot = Get-AuditusDotnetRoot $rid
$minimums = Get-AuditusReleaseMinimums $release $RuntimeMinimum
$missingRuntimes = Get-AuditusMissingRuntimes $dotnetRoot $minimums
if ($missingRuntimes.Count -gt 0) {
    $named = ($missingRuntimes.Keys | Sort-Object | ForEach-Object { "$_ $($missingRuntimes[$_]) or newer" }) -join ', '
    throw "Auditus needs $named in $dotnetRoot. Install the .NET Runtime and the ASP.NET Core Runtime 10 for $(Get-AuditusArchitecture $rid) from https://dotnet.microsoft.com/download/dotnet/10.0 and run the installation again. Nothing was changed."
}
Write-DistillStep ".NET runtimes found in $dotnetRoot"

$versionsDirectory = $layout.Versions
$versionDirectory = Join-Path $versionsDirectory $version
$currentLink = $layout.Current
$postgresRoot = $layout.Postgres
$postgresBin = $layout.PostgresBin
$configDirectory = $layout.Config
$secretsDirectory = $layout.Secrets
$certificatePath = $layout.Certificate
$keyRingDirectory = $layout.KeyRing
$helpersDirectory = $layout.Helpers
$logDirectory = $layout.Logs
$backupDirectory = $layout.Backups
$pgData = $layout.PgData
$sttModelDirectory = $layout.SttModels
$adminDirectory = $layout.Admin
$superUserSecret = $layout.SuperUserSecret
$connectionSecret = $layout.ConnectionSecret
$passwordSecret = $layout.CertificatePasswordSecret
$setupDirectory = $layout.Setup
$setupCodeFile = $layout.SetupCode
$scriptsDirectory = $layout.Scripts

if (Test-Path -LiteralPath $currentLink) {
    $activeTarget = [string](Get-Item -LiteralPath $currentLink -Force).Target
    $activeVersion = ''
    if ($activeTarget) { $activeVersion = Split-Path -Leaf $activeTarget.TrimEnd([char]92) }
    if ($activeVersion -and $activeVersion -ne $version) {
        throw "Auditus $activeVersion is installed in $programRoot; this package contains $version. Updating is not possible with this package yet: run Uninstall-Auditus.ps1 (it keeps the data) and install again. Nothing was changed."
    }
    $installedApi = Join-Path $currentLink $AuditusApiExecutable
    if ((Test-Path -LiteralPath $installedApi) -and (Get-AuditusPeRid $installedApi) -ne $rid) {
        throw "The Auditus installation in $programRoot is built for another processor than this package ($rid). Nothing was changed."
    }
}

Assert-AuditusPortAvailable $AuditusHttpPort $AuditusApiServiceName $programRoot
Assert-AuditusPortAvailable $AuditusSttPort $AuditusSttServiceName $programRoot

$runtimeBin = $postgresBin
if (-not (Test-Path -LiteralPath (Join-Path $postgresBin 'pg_ctl.exe'))) { $runtimeBin = Join-Path $PostgresDirectory 'bin' }
if (-not (Test-Path -LiteralPath (Join-Path $runtimeBin 'pg_ctl.exe'))) { throw "No PostgreSQL binaries below '$PostgresDirectory'." }
$runtimeMajor = Get-AuditusPostgresBinaryMajor $runtimeBin
$clusterMajor = Get-AuditusClusterMajor $pgData
if ($null -ne $clusterMajor -and $clusterMajor -ne $runtimeMajor) {
    throw "The Auditus database in '$pgData' was created with PostgreSQL $clusterMajor, this installation runs PostgreSQL $runtimeMajor. Nothing was changed; back up '$pgData' and ask for help with the move."
}

$certificateExists = Test-Path -LiteralPath $certificatePath
$passwordExists = Test-Path -LiteralPath $passwordSecret
$keysExist = (Test-Path -LiteralPath $keyRingDirectory) -and @(Get-ChildItem -LiteralPath $keyRingDirectory -Filter 'key-*.xml' -File).Count -gt 0
if ($certificateExists -ne $passwordExists) {
    throw "Of the key ring certificate '$certificatePath' and its password '$passwordSecret' only one exists. Restore the other from the backup; a new certificate could not open the stored keys. Nothing was changed."
}
if ($keysExist -and -not $certificateExists) {
    throw "The key ring '$keyRingDirectory' holds keys, but its certificate '$certificatePath' is missing. Restore it from the backup; a new certificate could not open the stored keys. Nothing was changed."
}
foreach ($secret in @($connectionSecret, $superUserSecret)) {
    if ($null -ne $clusterMajor -and -not (Test-Path -LiteralPath $secret)) {
        throw "The database '$pgData' exists, but its secret '$secret' is missing. Restore it from the backup. Nothing was changed."
    }
}
# Folders the installer owns and sets rights on. Folders below the program folder are left out: they inherit its rights, nobody but
# administrators can create them, and their owner is whoever installed (Windows' default owner is the creating account).
$managedFolders = @($programRoot, $dataRoot, $configDirectory, $secretsDirectory, $adminDirectory,
    $keyRingDirectory, $helpersDirectory, $logDirectory, $backupDirectory, $pgData, $sttModelDirectory, $setupDirectory)
foreach ($folder in $managedFolders) { Assert-AuditusSafeFolder $folder }

# --- 1. Visual C++ runtime (PostgreSQL and the speech engine are MSVC builds) ---------------------------------------------
if (Test-AuditusVcRuntime $rid) {
    Write-DistillStep 'Microsoft Visual C++ runtime is installed'
}
else {
    if (-not $VcRedistPath) { throw 'The Microsoft Visual C++ runtime is missing and no -VcRedistPath was given. Nothing was changed.' }
    Assert-AuditusVcRedistSignature $VcRedistPath
    Write-DistillStep 'Installing the Microsoft Visual C++ runtime'
    $vcProcess = Start-Process -FilePath $VcRedistPath -ArgumentList '/install', '/quiet', '/norestart' -Wait -PassThru
    if ($AuditusVcRedistSuccessCodes -notcontains $vcProcess.ExitCode) { throw "vc_redist exited with $($vcProcess.ExitCode)." }
    if (-not (Test-AuditusVcRuntime $rid)) { throw 'The Microsoft Visual C++ runtime is still missing after vc_redist.' }
}

# --- 2. Folders and rights -----------------------------------------------------------------------------------------------
Write-DistillStep "Preparing $programRoot and $dataRoot"
$apiSid = Get-AuditusServiceSid $AuditusApiServiceName
$sttSid = Get-AuditusServiceSid $AuditusSttServiceName
$adminSids = @($AuditusLocalSystemSid, $AuditusAdministratorsSid)
Set-AuditusDirectoryAccess $programRoot $adminSids @($AuditusAuthenticatedUsersSid, $apiSid, $sttSid, $AuditusNetworkServiceSid)
New-Item -ItemType Directory -Force -Path $versionsDirectory | Out-Null
Set-AuditusDirectoryAccess $dataRoot $adminSids @() @() @($apiSid, $sttSid)
Set-AuditusDirectoryAccess $configDirectory $adminSids @($apiSid)
Set-AuditusDirectoryAccess $secretsDirectory $adminSids @($apiSid)
foreach ($directory in @($keyRingDirectory, $helpersDirectory, $logDirectory)) { Set-AuditusDirectoryAccess $directory $adminSids @() @($apiSid) }
Set-AuditusDirectoryAccess $backupDirectory $adminSids
Set-AuditusDirectoryAccess $adminDirectory $adminSids
Set-AuditusDirectoryAccess $sttModelDirectory $adminSids @() @($sttSid)
$setupReaders = @(Get-AuditusGrantedUserSids $setupDirectory ($adminSids + $apiSid))
if ($SetupReaderSid -and $setupReaders -notcontains $SetupReaderSid) { $setupReaders += $SetupReaderSid }
Set-AuditusSetupFolderAccess $setupDirectory $apiSid $setupReaders

# --- 3. Secrets and key ring certificate (generated once, kept on every re-run) -------------------------------------------
if (-not $certificateExists) {
    Write-DistillStep 'Creating the key ring certificate'
    $certificatePassword = New-AuditusSecret $RetainedSecretBytes
    New-AuditusKeyRingCertificate $certificatePath $certificatePassword
    Write-AuditusSecretFile $passwordSecret $certificatePassword
    $certificatePassword = $null
}
else {
    Write-DistillStep 'Keeping the key ring certificate'
}

$superUserPassword = $null
if (Test-Path -LiteralPath $superUserSecret) { $superUserPassword = [System.IO.File]::ReadAllText($superUserSecret) }
elseif ($null -eq $clusterMajor) {
    $superUserPassword = New-AuditusSecret $RetainedSecretBytes
    Write-AuditusSecretFile $superUserSecret $superUserPassword
}
$databasePassword = $null
if (Test-Path -LiteralPath $connectionSecret) {
    $databasePassword = Get-AuditusConnectionValue ([System.IO.File]::ReadAllText($connectionSecret)) 'Password'
    if (-not $databasePassword) { throw "The connection secret '$connectionSecret' names no password. Nothing else was changed." }
}
elseif ($null -eq $clusterMajor) {
    $databasePassword = New-AuditusSecret $RetainedSecretBytes
}

# --- 4. PostgreSQL binaries, cluster and service --------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath (Join-Path $postgresBin 'pg_ctl.exe'))) {
    Write-DistillStep "Copying PostgreSQL from $PostgresDirectory"
    New-Item -ItemType Directory -Force -Path $postgresRoot | Out-Null
    foreach ($part in @('bin', 'lib', 'share')) {
        Copy-Item -Recurse -Force (Join-Path $PostgresDirectory $part) (Join-Path $postgresRoot $part)
    }
}

$postgresDataSids = @($AuditusLocalSystemSid, $AuditusAdministratorsSid, $AuditusNetworkServiceSid)
$clusterPort = Get-AuditusClusterPort $pgData
$postgresPort = $clusterPort
if ($null -eq $clusterMajor) {
    Write-DistillStep 'Initialising the database cluster'
    # initdb drops the Administrators group from its token, so the installing account itself needs access while it creates the
    # cluster and reads the password file (origin: Install-Klacks.ps1); the file lies in a folder of that account alone, not in TEMP.
    $installingUserSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    Set-AuditusDirectoryAccess $pgData ($postgresDataSids + $installingUserSid)
    $initdbFolder = Join-Path $adminDirectory ('initdb-' + [guid]::NewGuid().ToString('N'))
    Set-AuditusDirectoryAccess $initdbFolder @($AuditusLocalSystemSid, $installingUserSid)
    $passwordFile = Join-Path $initdbFolder 'password'
    try {
        Write-AuditusSecretFile $passwordFile $superUserPassword
        Invoke-AuditusNative (Join-Path $postgresBin 'initdb.exe') @('-D', $pgData, '-U', $AuditusSuperUser, '-E', 'UTF8',
            '--auth-local=scram-sha-256', '--auth-host=scram-sha-256', "--pwfile=$passwordFile", '--no-instructions')
    }
    finally {
        Remove-AuditusTree $initdbFolder 1 0
    }
}
# Also after a run that stopped between initdb and this block: without it PostgreSQL would listen on its default port.
if (-not $clusterPort) {
    $postgresPort = Select-AuditusFreePort $AuditusPostgresFirstPort $AuditusPostgresPortSearchCount
    Write-DistillStep "PostgreSQL uses port $postgresPort"
    Add-Content -Path (Join-Path $pgData 'postgresql.conf') -Encoding Ascii -Value @(
        '', '# Auditus on Windows (Install-Auditus.ps1)', "port = $postgresPort", "listen_addresses = '$AuditusLoopbackAddress'",
        "timezone = '$PostgresTimeZone'", "log_timezone = '$PostgresTimeZone'")
}
else {
    Write-DistillStep "The database keeps its port $postgresPort"
}
Set-AuditusDirectoryAccess $pgData $postgresDataSids

$connectionString = New-AuditusConnectionString $postgresPort $databasePassword
if (-not (Test-Path -LiteralPath $connectionSecret) -or [System.IO.File]::ReadAllText($connectionSecret) -ne $connectionString) {
    Write-AuditusSecretFile $connectionSecret $connectionString
}

$pgCtl = Join-Path $postgresBin 'pg_ctl.exe'
if (-not (Get-Service -Name $AuditusPostgresServiceName -ErrorAction SilentlyContinue)) {
    Write-DistillStep "Registering service $AuditusPostgresServiceName"
    Invoke-AuditusNative $pgCtl @('register', '-N', $AuditusPostgresServiceName, '-U', $AuditusNetworkServiceAccount, '-D', $pgData, '-S', 'auto', '-w')
}
# pg_ctl register without -U runs the service as LocalSystem; a service from an older run is moved to NetworkService as well.
if ((Get-CimInstance -ClassName Win32_Service -Filter "Name='$AuditusPostgresServiceName'").StartName -ne $AuditusNetworkServiceAccount) {
    Stop-Service -Name $AuditusPostgresServiceName -ErrorAction SilentlyContinue
    Invoke-AuditusNative 'sc.exe' @('config', $AuditusPostgresServiceName, 'obj=', $AuditusNetworkServiceAccount) | Out-Null
}
if ((Get-Service -Name $AuditusPostgresServiceName).Status -ne 'Running') { Start-Service -Name $AuditusPostgresServiceName }

# The API's role is no superuser (a superuser could run programs as the database service through COPY ... PROGRAM); it owns its
# database. The superuser password is only in the administrators' folder. SQL with a password goes in through standard input,
# never on a command line other processes can read.
$env:PGPASSWORD = $superUserPassword
try {
    $psql = Join-Path $postgresBin 'psql.exe'
    $connection = @('-h', $AuditusLoopbackAddress, '-p', "$postgresPort", '-U', $AuditusSuperUser, '-d', 'postgres', '-w', '-v', 'ON_ERROR_STOP=1')
    $roleExists = & $psql @connection -tAc "SELECT 1 FROM pg_roles WHERE rolname = '$AuditusDatabaseUser'"
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL on port $postgresPort does not answer." }
    if ("$roleExists".Trim() -ne '1') {
        Write-DistillStep "Creating the database role $AuditusDatabaseUser"
        $exitCode = Invoke-AuditusPsqlScript $psql $connection "CREATE ROLE $AuditusDatabaseUser LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '$databasePassword';" @($databasePassword, $superUserPassword)
        if ($exitCode -ne 0) { throw "The database role $AuditusDatabaseUser could not be created." }
    }
    $databaseExists = & $psql @connection -tAc "SELECT 1 FROM pg_database WHERE datname = '$AuditusDatabaseName'"
    if ("$databaseExists".Trim() -ne '1') {
        Write-DistillStep "Creating the database $AuditusDatabaseName"
        Invoke-AuditusNative $psql ($connection + @('-q', '-c', "CREATE DATABASE $AuditusDatabaseName OWNER $AuditusDatabaseUser ENCODING 'UTF8' TEMPLATE template0"))
    }
}
finally {
    Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue
}
$superUserPassword = $null
$databasePassword = $null
$connectionString = $null

# --- 5. Program version and "current" junction --------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $versionDirectory)) {
    Write-DistillStep "Installing Auditus $version"
    $staging = Join-Path $layout.Staging ([guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $staging | Out-Null
    Copy-Item -Recurse -Force -Path (Join-Path $bundle '*') -Destination $staging
    Move-Item -LiteralPath $staging -Destination $versionDirectory
    Remove-Item -LiteralPath $layout.Staging -Recurse -Force -ErrorAction SilentlyContinue
}
if (-not (Test-Path -LiteralPath $currentLink)) {
    cmd /c mklink /J "$currentLink" "$versionDirectory" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Could not create the junction $currentLink." }
}
# The scripts needed after the installation; written again on every run (they inherit the rights of the program folder).
New-Item -ItemType Directory -Force -Path $scriptsDirectory | Out-Null
foreach ($name in $AuditusInstalledScripts) {
    $source = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot $name))
    $target = [System.IO.Path]::GetFullPath((Join-Path $scriptsDirectory $name))
    if ($source -ne $target) { Copy-Item -LiteralPath $source -Destination $target -Force }
}

# --- 6. Event log sources (the virtual accounts cannot create them; a missing source breaks logging, Klacks v1.0.49) --------
foreach ($source in @($AuditusApiEventSource, $AuditusSttEventSource)) {
    if (-not [System.Diagnostics.EventLog]::SourceExists($source)) {
        Write-DistillStep "Registering event log source $source"
        [System.Diagnostics.EventLog]::CreateEventSource($source, $AuditusEventLogName)
    }
}

# --- 7. Services ----------------------------------------------------------------------------------------------------------
$timeZoneId = (Get-TimeZone).Id
$baseUrl = Get-AuditusBaseUrl
$sttUrl = "http://${AuditusLoopbackAddress}:$AuditusSttPort"
$apiEnvironment = @(
    'ASPNETCORE_ENVIRONMENT=Production', 'DOTNET_ENVIRONMENT=Production', "Urls=$baseUrl",
    "AUDITUS_SECRETS_DIRECTORY=$secretsDirectory", "Security__KeyRingPath=$keyRingDirectory",
    "Security__KeyRingCertificatePath=$certificatePath", "Helpers__DataPath=$helpersDirectory",
    "Auditus__Speech__LocalSttUrl=$sttUrl/", "Auditus__TimeZoneId=$timeZoneId",
    'Auditus__Deployment__RequireSetupCode=true', "Auditus__Deployment__SetupCodePath=$setupCodeFile")
$sttEnvironment = @(
    'ASPNETCORE_ENVIRONMENT=Production', 'DOTNET_ENVIRONMENT=Production', "ASPNETCORE_URLS=$sttUrl",
    "AllowedHosts=$AuditusLoopbackAddress;localhost", "Stt__ModelDirectory=$sttModelDirectory", "Stt__NumThreads=$SttThreads",
    "Stt__IdleUnloadSeconds=$SttIdleUnloadSeconds")
$services = @(
    @{ Name = $AuditusSttServiceName; Exe = (Join-Path $currentLink $AuditusSttExecutable); Display = "$AuditusDisplayName Speech";
        Description = 'Speech recognition and voice of Auditus, only on this PC.'; DependsOn = @(); Environment = $sttEnvironment },
    @{ Name = $AuditusApiServiceName; Exe = (Join-Path $currentLink $AuditusApiExecutable); Display = $AuditusDisplayName;
        Description = "Auditus on $baseUrl/"; DependsOn = @($AuditusPostgresServiceName); Environment = $apiEnvironment })
foreach ($service in $services) {
    $existing = Get-Service -Name $service.Name -ErrorAction SilentlyContinue
    if ($existing -and $existing.Status -ne 'Stopped') {
        Write-DistillStep "Stopping service $($service.Name) to apply its settings"
        Stop-Service -Name $service.Name -Force
        $existing.WaitForStatus('Stopped', $AuditusServiceStopTimeout)
    }
    Register-AuditusService $service.Name $service.Exe $service.Display $service.Description $service.DependsOn $service.Environment
}
# Started without waiting: the API migrates the database before it reports "running", Start-Service would block on it
# (Klacks lesson: SCM start timeout). Wait-AuditusHealthy is the only place that waits.
foreach ($service in $services) {
    Write-DistillStep "Starting service $($service.Name)"
    (Get-Service -Name $service.Name).Start()
}

# --- 8. Health -----------------------------------------------------------------------------------------------------------
Write-DistillStep "Waiting for Auditus on $baseUrl/"
if (Wait-AuditusHealthy $HealthTimeoutSeconds) {
    Write-Host "Auditus $version is running: $baseUrl/" -ForegroundColor Green
    Write-DistillStep $AuditusReadyMarker
}
else {
    throw "Auditus did not answer on $(Get-AuditusHealthUrl) within $HealthTimeoutSeconds seconds; see Get-AuditusDiagnostics.ps1 and the Application event log (source $AuditusApiEventSource)."
}
Write-Host "First visit: open Auditus from the Start menu, or run $scriptsDirectory\Open-Auditus.ps1 in a PowerShell window that is NOT run as administrator; it opens the setup with the setup code in the link." -ForegroundColor Green
