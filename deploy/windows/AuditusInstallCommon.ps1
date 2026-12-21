# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Shared names and helpers of the Auditus install scripts (Install-Auditus.ps1, Install-AuditusPackage.ps1, Uninstall-Auditus.ps1,
# Get-AuditusDiagnostics.ps1, Reset-AuditusOwner.ps1, Save-AuditusPayload.ps1, Test-AuditusSetupPorts.ps1, Test-AuditusSetupRuntime.ps1,
# New-AuditusPackage.ps1, Get-AuditusRuntimePin.ps1) and of the launcher Open-Auditus.ps1. Dot-sourced, never run on its own; it changes
# nothing when loaded. The names, folders and ports are the table of spec section 5
# (docs/superpowers/specs/2026-12-14-cogiart-auditus-windows-installer-design.md in the super repository), kept apart from Klacks so
# both products run side by side on one PC. Every variable starts with "Auditus" so a dot-sourcing script never collides with it
# or with an automatic variable of PowerShell (Klacks lesson 2026-10-13).
# Several helpers are copies of Klacks.Api deploy/native/windows/Install-Klacks.ps1 (origin noted at each), renamed.
#
# Windows PowerShell 5.1 compatible on purpose: it is the only PowerShell every Windows 10/11 machine has.

$AuditusDisplayName = 'Auditus'
$AuditusFolderName = 'CogiArtAuditus'
$AuditusApiServiceName = 'CogiArtAuditus'
$AuditusPostgresServiceName = 'CogiArtAuditusPostgres'
$AuditusSttServiceName = 'CogiArtAuditusStt'
# Reserved for the updater of package P7; no script registers it yet, the uninstaller removes it when present.
$AuditusUpdaterServiceName = 'CogiArtAuditusUpdater'
$AuditusServiceNames = @($AuditusUpdaterServiceName, $AuditusApiServiceName, $AuditusSttServiceName, $AuditusPostgresServiceName)
$AuditusHttpPort = 5080
$AuditusPostgresFirstPort = 5470
$AuditusPostgresPortSearchCount = 100
$AuditusSttPort = 5095
$AuditusLoopbackAddress = '127.0.0.1'
# Event log sources: the API logs under its ApplicationName; Klacks.Stt under its own (shared with Klacks, never removed).
$AuditusApiEventSource = 'CogiArt.Auditus.Api'
$AuditusUpdaterEventSource = 'CogiArt.Auditus.Updater'
$AuditusSttEventSource = 'Klacks.Stt'
$AuditusEventLogName = 'Application'
$AuditusDatabaseName = 'auditus'
$AuditusDatabaseUser = 'auditus'
# Superuser of the cluster (initdb); its password lives only in the administrators' folder <DataRoot>\admin.
$AuditusSuperUser = 'postgres'
$AuditusAdminFolderName = 'admin'
$AuditusSuperUserPasswordFile = 'postgres-superuser-password'
$AuditusApiExecutable = 'app\CogiArt.Auditus.Api.exe'
$AuditusSttExecutable = 'stt\Klacks.Stt.exe'
$AuditusReleaseFileName = 'RELEASE'
$AuditusSecretsFolderName = 'secrets'
$AuditusConnectionStringSecret = 'ConnectionStrings__Default'
$AuditusCertificatePasswordSecret = 'Security__KeyRingCertificatePassword'
$AuditusCertificateFileName = 'keyring-certificate.pfx'
$AuditusCertificateSubject = 'CN=CogiArt Auditus key ring'
$AuditusCertificateKeyBits = 4096
$AuditusCertificateValidYears = 20
$AuditusNetCoreFramework = 'Microsoft.NETCore.App'
$AuditusAspNetCoreFramework = 'Microsoft.AspNetCore.App'
$AuditusRequiredFrameworks = @($AuditusNetCoreFramework, $AuditusAspNetCoreFramework)
# The .NET pin of a package (Get-AuditusRuntimePin.ps1): the version and the Microsoft installers the setup installs when a PC lacks
# the runtime. The threshold is the minimum of RELEASE; the pin is only the install source.
$AuditusRuntimePinFileName = 'runtime.json'
$AuditusSupportedRids = @('win-x64', 'win-arm64')
# Folder layout (spec section 5): <ProgramRoot>\versions\<x.y.z>, <ProgramRoot>\current (junction to the active version),
# <ProgramRoot>\pgsql; below <DataRoot>: config (with secrets and the key ring certificate), keyring, helpers, logs, backups, admin,
# pgdata, stt-models. Get-AuditusLayout turns them into absolute paths.
$AuditusVersionsFolderName = 'versions'
$AuditusCurrentLinkName = 'current'
$AuditusStagingFolderName = 'staging'
$AuditusPostgresFolderName = 'pgsql'
$AuditusConfigFolderName = 'config'
$AuditusKeyRingFolderName = 'keyring'
$AuditusHelpersFolderName = 'helpers'
$AuditusLogsFolderName = 'logs'
$AuditusBackupsFolderName = 'backups'
$AuditusPgDataFolderName = 'pgdata'
$AuditusSttModelsFolderName = 'stt-models'
# <DataRoot>\setup holds the one-time setup code of the first start (Auditus:Deployment:SetupCodePath, file name as SetupCodeRules.FileName).
$AuditusSetupFolderName = 'setup'
$AuditusSetupCodeFileName = 'setup-code.txt'
# <ProgramRoot>\scripts: the scripts needed after the installation (launcher, reset, diagnostics), copied there by Install-Auditus.ps1.
$AuditusScriptsFolderName = 'scripts'
$AuditusLauncherScriptName = 'Open-Auditus.ps1'
$AuditusResetScriptName = 'Reset-AuditusOwner.ps1'
$AuditusDiagnosticsScriptName = 'Get-AuditusDiagnostics.ps1'
$AuditusInstalledScripts = @('AuditusInstallCommon.ps1', $AuditusLauncherScriptName, $AuditusResetScriptName, $AuditusDiagnosticsScriptName)
# Windows PowerShell below the system folder: elevated relaunches start this one, never whatever "powershell" resolves to.
$AuditusWindowsPowerShellPath = 'WindowsPowerShell\v1.0\powershell.exe'
$AuditusHealthPath = '/health'
# The anonymous session state of the API (GET); while its "state" is SetupRequired the first setup is open.
$AuditusSessionPath = '/api/session'
$AuditusSetupOpenState = 'SetupRequired'
# The setup page and the fragment that carries the code (/setup#code=XXXX-XXXX-XXXX-XXXX, as the setup link of a server).
$AuditusSetupPagePath = '/setup'
$AuditusSetupCodeFragment = '#code='
# The shape of a setup code (SetupCodeRules: four groups of four characters of its alphabet, separated by '-').
$AuditusSetupCodePattern = '^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{4}(-[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{4}){3}\z'
# The SID shape of an account that may get read access to the setup folder: a local or domain account (S-1-5-21-...) or a Microsoft
# Entra account (S-1-12-1-...), whose last part (the relative id) is at least 1000, the first id Windows gives to a created account
# (below are the built-in ones such as Administrator 500 or the group "None" 513). It is a shape check: well-known SIDs (Everyone,
# Authenticated Users, built-in groups, SYSTEM) never pass, but a created local or domain group shares the shape; the entry points that
# grant on a SID from outside (-GrantSetupRead, -SetupReaderSid) also ask Windows that it is a user (Test-AuditusUserAccount).
$AuditusUserSidPattern = '^S-1-(5-21|12-1)(-[0-9]{1,10}){4}\z'
$AuditusFirstAccountRid = 1000
# SID_NAME_USE of LookupAccountSid for a user account (SidTypeUser).
$AuditusSidTypeUser = 1
$AuditusAccountNameCapacity = 256
# Package folder of Install-AuditusPackage.ps1: bundle\, pgsql\ (the PostgreSQL folder name above), vc_redist.<arch>.exe, scripts\.
$AuditusPackageBundleFolderName = 'bundle'
# The last progress line of a successful install (Setup.exe of P4 and Install-AuditusPackage.ps1 read it); Install-AuditusPackage.ps1
# adds COMPLETED or FAILED when READY did not come (installer\Auditus.iss uses the same words, guard test WindowsSetupGuardTests).
$AuditusReadyMarker = 'READY'
$AuditusCompletedMarker = 'COMPLETED'
$AuditusFailedMarker = 'FAILED'
# Exit codes of the checks the setup runs before any change (Test-AuditusSetupPorts.ps1, Test-AuditusSetupRuntime.ps1): passed;
# found something (a port held by another program, a missing framework); the check itself failed; a port Windows refuses to bind.
$AuditusCheckPassed = 0
$AuditusCheckFound = 1
$AuditusCheckFailed = 2
$AuditusCheckReservedPort = 3
$AuditusCheckFieldSeparator = '|'
$AuditusServiceStopTimeout = [TimeSpan]::FromMinutes(2)

$AuditusLocalSystemSid = 'S-1-5-18'
$AuditusAdministratorsSid = 'S-1-5-32-544'
$AuditusNetworkServiceSid = 'S-1-5-20'
$AuditusNetworkServiceAccount = 'NT AUTHORITY\NetworkService'
$AuditusAuthenticatedUsersSid = 'S-1-5-11'
$AuditusTrustedInstallerSid = 'S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464'
$AuditusTrustedOwnerSids = @($AuditusLocalSystemSid, $AuditusAdministratorsSid, $AuditusTrustedInstallerSid)

# Win32_Processor.Architecture: 9 = x64, 12 = ARM64. PE machine: 0x8664 = x64, 0xAA64 = arm64.
$AuditusProcessorArchitectures = @{ 9 = 'win-x64'; 12 = 'win-arm64' }
$AuditusPeMachines = @{ 0x8664 = 'win-x64'; 0xAA64 = 'win-arm64' }
$AuditusPeHeaderBytes = 4096
# vc_redist.<arch> registers itself below these keys (subkey x64 or arm64), depending on the installer under the 64-bit or the
# WOW6432Node view (origin: Install-Klacks.ps1).
$AuditusVcRuntimeKeyRoots = @(
    'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes',
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes')
# 1638: a newer version is already installed; 3010: installed, a restart is pending.
$AuditusVcRedistSuccessCodes = @(0, 1638, 3010)
$AuditusMicrosoftPublisher = 'Microsoft Corporation'
$AuditusVcRedistOriginalName = 'VC_redist'

function Write-DistillStep([string]$Message) {
    Write-Host "==> $Message" -ForegroundColor Cyan
    # AUDITUS_STATUS_FILE is set by a wrapper (Setup.exe of P4) that shows the last line; best effort, a lost line never aborts.
    if ($env:AUDITUS_STATUS_FILE) { try { Add-Content -Path $env:AUDITUS_STATUS_FILE -Value $Message -Encoding Ascii } catch { } }
}

function Test-AuditusAdministrator {
    $principal = New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

# The 64-bit program folder (C:\Program Files). A 32-bit PowerShell on a 64-bit Windows would get C:\Program Files (x86) and the
# redirected system folder, so the scripts refuse to run there instead of acting on the wrong folders.
function Get-AuditusProgramFilesFolder {
    if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) {
        throw "This is a 32-bit PowerShell. Start the Auditus scripts with the 64-bit Windows PowerShell ($(Join-Path (Join-Path ([Environment]::GetFolderPath('Windows')) 'System32') $AuditusWindowsPowerShellPath))."
    }
    return [Environment]::GetFolderPath('ProgramFiles')
}

function Get-AuditusWindowsPowerShell {
    [void](Get-AuditusProgramFilesFolder)
    return (Join-Path ([Environment]::GetFolderPath('System')) $AuditusWindowsPowerShellPath)
}

function Get-AuditusProgramRoot { return (Join-Path (Get-AuditusProgramFilesFolder) $AuditusFolderName) }

function Get-AuditusDataRoot { return (Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) $AuditusFolderName) }

# The address of Auditus on this PC, without a trailing slash, and its health check.
function Get-AuditusBaseUrl { return "http://${AuditusLoopbackAddress}:$AuditusHttpPort" }

function Get-AuditusHealthUrl { return (Get-AuditusBaseUrl) + $AuditusHealthPath }

function Get-AuditusSessionUrl { return (Get-AuditusBaseUrl) + $AuditusSessionPath }

# The address the launcher opens: the setup page with the code in the fragment, the setup page alone (no readable code), or the start
# page once the setup is done. A code that does not have the shape of a setup code is never put into the address.
function Get-AuditusLaunchUrl([bool]$SetupOpen, [string]$Code) {
    $base = Get-AuditusBaseUrl
    if (-not $SetupOpen) { return "$base/" }
    if ($Code -and $Code -cmatch $AuditusSetupCodePattern) { return $base + $AuditusSetupPagePath + $AuditusSetupCodeFragment + $Code }
    return $base + $AuditusSetupPagePath
}

# Every absolute path of an installation, from the two roots and the folder names above.
function Get-AuditusLayout {
    $programRoot = Get-AuditusProgramRoot
    $dataRoot = Get-AuditusDataRoot
    $config = Join-Path $dataRoot $AuditusConfigFolderName
    $secrets = Join-Path $config $AuditusSecretsFolderName
    $admin = Join-Path $dataRoot $AuditusAdminFolderName
    $postgres = Join-Path $programRoot $AuditusPostgresFolderName
    $setup = Join-Path $dataRoot $AuditusSetupFolderName
    return [pscustomobject]@{
        ProgramRoot = $programRoot
        Versions = Join-Path $programRoot $AuditusVersionsFolderName
        Current = Join-Path $programRoot $AuditusCurrentLinkName
        Staging = Join-Path $programRoot $AuditusStagingFolderName
        Postgres = $postgres
        PostgresBin = Join-Path $postgres 'bin'
        Scripts = Join-Path $programRoot $AuditusScriptsFolderName
        DataRoot = $dataRoot
        Config = $config
        Secrets = $secrets
        Certificate = Join-Path $config $AuditusCertificateFileName
        ConnectionSecret = Join-Path $secrets $AuditusConnectionStringSecret
        CertificatePasswordSecret = Join-Path $secrets $AuditusCertificatePasswordSecret
        KeyRing = Join-Path $dataRoot $AuditusKeyRingFolderName
        Helpers = Join-Path $dataRoot $AuditusHelpersFolderName
        Logs = Join-Path $dataRoot $AuditusLogsFolderName
        Backups = Join-Path $dataRoot $AuditusBackupsFolderName
        Admin = $admin
        SuperUserSecret = Join-Path $admin $AuditusSuperUserPasswordFile
        PgData = Join-Path $dataRoot $AuditusPgDataFolderName
        SttModels = Join-Path $dataRoot $AuditusSttModelsFolderName
        Setup = $setup
        SetupCode = Join-Path $setup $AuditusSetupCodeFileName
    }
}

# The command line of a script relaunch (powershell.exe -File <script> ...) that hands over the given bound parameters: a switch as its
# name, every other value as name and quoted value. Start-Process of Windows PowerShell 5.1 joins the list with spaces and quotes
# nothing itself, so each value is quoted by the rules Windows splits a command line with (CommandLineToArgvW).
function ConvertTo-AuditusRelaunchArguments([string]$ScriptPath, [System.Collections.IDictionary]$BoundParameters) {
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (ConvertTo-AuditusQuotedArgument $ScriptPath))
    foreach ($name in @($BoundParameters.Keys | Sort-Object)) {
        $value = $BoundParameters[$name]
        if ($value -is [System.Management.Automation.SwitchParameter]) {
            if ($value.IsPresent) { $arguments += "-$name" }
            continue
        }
        $arguments += @("-$name", (ConvertTo-AuditusQuotedArgument ([string]$value)))
    }
    return $arguments
}

# One argument in double quotes: a double quote becomes \", backslashes in front of a double quote or of the closing quote are doubled.
function ConvertTo-AuditusQuotedArgument([string]$Value) {
    $builder = New-Object System.Text.StringBuilder
    [void]$builder.Append('"')
    $backslashes = 0
    foreach ($character in $Value.ToCharArray()) {
        if ($character -eq [char]92) { $backslashes++; continue }
        if ($character -eq [char]34) {
            [void]$builder.Append([string][char]92 * (2 * $backslashes + 1))
        }
        elseif ($backslashes -gt 0) {
            [void]$builder.Append([string][char]92 * $backslashes)
        }
        $backslashes = 0
        [void]$builder.Append($character)
    }
    [void]$builder.Append([string][char]92 * (2 * $backslashes))
    [void]$builder.Append('"')
    return $builder.ToString()
}

# Origin: Install-Klacks.ps1 Invoke-Native.
function Invoke-AuditusNative([string]$FilePath, [string[]]$ArgumentList) {
    & $FilePath @ArgumentList
    if ($LASTEXITCODE -ne 0) { throw "'$FilePath $($ArgumentList -join ' ')' exited with $LASTEXITCODE." }
}

# The per-service SID Windows derives from the name: S-1-5-80 plus the five little-endian DWORDs of the SHA-1 of the upper-cased
# UTF-16 name; equal to "sc.exe showsid <name>", so no account lookup is needed (origin: Install-Klacks.ps1 Get-ServiceSid).
function Get-AuditusServiceSid([string]$ServiceName) {
    $sha1 = [System.Security.Cryptography.SHA1]::Create()
    try { $hash = $sha1.ComputeHash([System.Text.Encoding]::Unicode.GetBytes($ServiceName.ToUpperInvariant())) } finally { $sha1.Dispose() }
    $subAuthorities = for ($index = 0; $index -lt 5; $index++) { [BitConverter]::ToUInt32($hash, $index * 4) }
    return 'S-1-5-80-' + ($subAuthorities -join '-')
}

# The rights of a folder as an explicit list of well-known or service SIDs (account names are localised, e.g.
# VORDEFINIERT\Administratoren on German Windows), owned by the Administrators group, nothing inherited. FullControl, ReadAndExecute
# and Modify apply to the folder and everything below; ListSids may only open the folder itself (to reach a subfolder). A missing
# folder is created with these rights in one step, so no other account ever holds it (C:\ProgramData lets every user create folders);
# an existing one gets them replaced. Origin: Install-Klacks.ps1 Set-DirectoryAccess, extended by owner and creation.
function Set-AuditusDirectoryAccess([string]$Path, [string[]]$FullControlSids, [string[]]$ReadSids = @(), [string[]]$ModifySids = @(),
    [string[]]$ListSids = @()) {
    $acl = New-Object System.Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false)
    $acl.SetOwner((New-Object System.Security.Principal.SecurityIdentifier($AuditusAdministratorsSid)))
    $entries = @(
        @{ Sids = $FullControlSids; Rights = 'FullControl'; Inheritance = 'ContainerInherit,ObjectInherit' },
        @{ Sids = $ReadSids; Rights = 'ReadAndExecute'; Inheritance = 'ContainerInherit,ObjectInherit' },
        @{ Sids = $ModifySids; Rights = 'Modify'; Inheritance = 'ContainerInherit,ObjectInherit' },
        @{ Sids = $ListSids; Rights = 'ReadAndExecute'; Inheritance = 'None' })
    foreach ($entry in $entries) {
        foreach ($sid in $entry.Sids) {
            $identity = New-Object System.Security.Principal.SecurityIdentifier($sid)
            $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
                $identity, $entry.Rights, $entry.Inheritance, 'None', 'Allow')
            $acl.AddAccessRule($rule)
        }
    }
    if (Test-Path -LiteralPath $Path) {
        Set-Acl -LiteralPath $Path -AclObject $acl
    }
    else {
        [System.IO.Directory]::CreateDirectory($Path, $acl) | Out-Null
    }
}

# True for a SID of the account shape ($AuditusUserSidPattern, relative id at least $AuditusFirstAccountRid); false for well-known SIDs
# and anything else. Shape only: it asks Windows nothing (Test-AuditusUserAccount does).
function Test-AuditusUserSid([string]$Sid) {
    if (-not ($Sid -cmatch $AuditusUserSidPattern)) { return $false }
    return ([UInt64]($Sid.Split('-')[-1]) -ge $AuditusFirstAccountRid)
}

# The SID_NAME_USE Windows reports for a SID (1 user, 2 group, 4 alias, 5 well-known group, ...), or 0 when Windows does not know it.
function Get-AuditusSidUse([string]$Sid) {
    if (-not ('Auditus.SidLookup' -as [type])) {
        Add-Type -Namespace 'Auditus' -Name 'SidLookup' -MemberDefinition (
            '[System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)] ' +
            'public static extern bool LookupAccountSid(string systemName, byte[] sid, System.Text.StringBuilder name, ref int nameLength, ' +
            'System.Text.StringBuilder domain, ref int domainLength, out int use);')
    }
    $identifier = New-Object System.Security.Principal.SecurityIdentifier($Sid)
    $bytes = New-Object byte[] ($identifier.BinaryLength)
    $identifier.GetBinaryForm($bytes, 0)
    $name = New-Object System.Text.StringBuilder $AuditusAccountNameCapacity
    $domain = New-Object System.Text.StringBuilder $AuditusAccountNameCapacity
    $nameLength = $AuditusAccountNameCapacity
    $domainLength = $AuditusAccountNameCapacity
    $use = 0
    if (-not [Auditus.SidLookup]::LookupAccountSid($null, $bytes, $name, [ref]$nameLength, $domain, [ref]$domainLength, [ref]$use)) { return 0 }
    return $use
}

# True only for the SID of an existing user account: the shape of Test-AuditusUserSid and Windows names it a user (not a group).
function Test-AuditusUserAccount([string]$Sid) {
    if (-not (Test-AuditusUserSid $Sid)) { return $false }
    return ((Get-AuditusSidUse $Sid) -eq $AuditusSidTypeUser)
}

# The rights of the setup folder: SYSTEM and Administrators full, the API account modify (it writes and renews the code), read for the
# given user accounts. Every other entry is dropped, deny entries included.
function Set-AuditusSetupFolderAccess([string]$Path, [string]$ApiSid, [string[]]$ReaderSids) {
    Set-AuditusDirectoryAccess $Path @($AuditusLocalSystemSid, $AuditusAdministratorsSid) $ReaderSids @($ApiSid)
}

# The user SIDs that hold an explicit allow entry on a folder besides the given ones: the read grants of an earlier installation and of
# Open-Auditus.ps1, so a re-run keeps them. Empty for a missing folder.
function Get-AuditusGrantedUserSids([string]$Path, [string[]]$KnownSids) {
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    $sids = @()
    foreach ($rule in (Get-Acl -LiteralPath $Path).GetAccessRules($true, $false, [System.Security.Principal.SecurityIdentifier])) {
        $sid = $rule.IdentityReference.Value
        if ($rule.AccessControlType -ne 'Allow' -or $KnownSids -contains $sid -or $sids -contains $sid) { continue }
        if (Test-AuditusUserSid $sid) { $sids += $sid }
    }
    return $sids
}

# Adds one inherited read entry for a person's account to a folder (the grant of Open-Auditus.ps1 on the setup folder). Only the access
# list is written: the owner and the other entries stay, and Windows passes the entry on to the files below, also to a code the API
# renews later (a temporary file renamed in the folder). Throws for anything but a user SID.
function Add-AuditusReadAccess([string]$Path, [string]$Sid) {
    if (-not (Test-AuditusUserSid $Sid)) { throw "'$Sid' is not the SID of a user account; nothing was changed." }
    $directory = New-Object System.IO.DirectoryInfo($Path)
    $acl = $directory.GetAccessControl([System.Security.AccessControl.AccessControlSections]::Access)
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
        (New-Object System.Security.Principal.SecurityIdentifier($Sid)), 'ReadAndExecute', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
    $acl.AddAccessRule($rule)
    $directory.SetAccessControl($acl)
}

# Throws when an existing folder is a link (junction or symbolic link) or is owned by anybody but SYSTEM, the Administrators group
# or TrustedInstaller: a folder another user created beforehand (C:\ProgramData lets every user create folders) would let that user
# take its rights back, and a link would make the elevated installer change rights or write secrets elsewhere.
function Assert-AuditusSafeFolder([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    if (-not $item) { return }
    if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
        throw "'$Path' is a link. Auditus does not install into a linked folder; remove the link and run the installation again. Nothing was changed."
    }
    $owner = (Get-Acl -LiteralPath $Path).GetOwner([System.Security.Principal.SecurityIdentifier]).Value
    if ($AuditusTrustedOwnerSids -notcontains $owner) {
        throw "'$Path' belongs to another account ($owner). Auditus only uses folders that belong to the administrators; remove it (back up its content first) and run the installation again. Nothing was changed."
    }
}

# Deletes a folder tree without following links: rd removes a junction or symbolic link below the folder as a link and never enters
# its target (Remove-Item of Windows PowerShell 5.1 may). A file handle can outlive its process for a moment (virus scanners,
# emulation), so a folder that is still there is retried (origin: Uninstall-Klacks.ps1 Remove-DirectoryWithRetry).
function Remove-AuditusTree([string]$Path, [int]$Attempts, [int]$DelaySeconds) {
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        if (-not (Test-Path -LiteralPath $Path)) { return }
        & (Join-Path ([Environment]::GetFolderPath('System')) 'cmd.exe') /d /c rd /s /q $Path | Out-Null
        if (-not (Test-Path -LiteralPath $Path)) { return }
        if ($attempt -lt $Attempts) {
            Write-Warning "Files in $Path are still in use, retrying ($attempt/$Attempts)."
            Start-Sleep -Seconds $DelaySeconds
        }
    }
    throw "Could not delete $Path completely."
}

# The lines of a bundle's RELEASE file ("version 1.0.0", "rid win-x64", "runtime Microsoft.NETCore.App 10.0.0", ...) as an object
# with Version, Rid and Runtimes (framework name -> minimum version). Unknown lines are ignored; a missing version or rid throws.
function Read-AuditusRelease([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { throw "The bundle has no $AuditusReleaseFileName file ($Path)." }
    $release = [pscustomobject]@{ Version = ''; Rid = ''; Runtimes = @{} }
    foreach ($line in [System.IO.File]::ReadAllLines($Path)) {
        $parts = $line.Trim().Split(' ')
        if ($parts.Count -eq 2 -and $parts[0] -eq 'version') { $release.Version = $parts[1] }
        elseif ($parts.Count -eq 2 -and $parts[0] -eq 'rid') { $release.Rid = $parts[1] }
        elseif ($parts.Count -eq 3 -and $parts[0] -eq 'runtime') { $release.Runtimes[$parts[1]] = $parts[2] }
    }
    if ($release.Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.-]*)?$') { throw "$Path names no valid version ('$($release.Version)')." }
    if ($AuditusSupportedRids -notcontains $release.Rid) { throw "$Path names no supported runtime identifier ('$($release.Rid)')." }
    return $release
}

# The architecture part of a runtime identifier (win-x64 -> x64, win-arm64 -> arm64): the name Windows, .NET and Microsoft's
# installers use. Every value derived from a runtime identifier goes through this function or the ones below.
function Get-AuditusArchitecture([string]$Rid) {
    if ($AuditusSupportedRids -notcontains $Rid) { throw "'$Rid' is no supported runtime identifier." }
    return $Rid.Substring($Rid.IndexOf('-') + 1)
}

# The file name of the Visual C++ redistributable of a runtime identifier in a package (vc_redist.<arch>.exe, Microsoft's name).
function Get-AuditusVcRedistFileName([string]$Rid) { return "vc_redist.$(Get-AuditusArchitecture $Rid).exe" }

# The file name of the setup without .exe: Auditus-Setup-win-<arch> (web) or Auditus-Setup-Store-win-<arch> (store).
function Get-AuditusSetupBaseName([string]$Rid, [string]$Flavour) {
    $architecture = Get-AuditusArchitecture $Rid
    if ($Flavour -eq 'store') { return "Auditus-Setup-Store-win-$architecture" }
    if ($Flavour -eq 'web') { return "Auditus-Setup-win-$architecture" }
    throw "'$Flavour' is no setup flavour."
}

# The same minimum version for every framework Auditus needs (framework name -> version), as Get-AuditusMissingRuntimes takes it.
function New-AuditusRuntimeMinimums([string]$Version) {
    $minimums = @{}
    foreach ($framework in $AuditusRequiredFrameworks) { $minimums[$framework] = $Version }
    return $minimums
}

# The minimums of a bundle's RELEASE (framework name -> version), each raised to -RuntimeMinimum when that is higher.
function Get-AuditusReleaseMinimums($Release, [string]$RuntimeMinimum = '') {
    $minimums = @{}
    foreach ($framework in $AuditusRequiredFrameworks) {
        if (-not $Release.Runtimes.ContainsKey($framework)) { throw "RELEASE names no minimum for $framework." }
        $minimums[$framework] = Select-AuditusHigherVersion $Release.Runtimes[$framework] $RuntimeMinimum
    }
    return $minimums
}

# The numeric part of a runtime folder name ("10.0.16", "10.0.0-rc.2.25502.107" -> 10.0.0); $null when it is no version.
function ConvertTo-AuditusRuntimeVersion([string]$Text) {
    $numeric = $Text.Split('-')[0]
    $parsed = $null
    if ([System.Version]::TryParse($numeric, [ref]$parsed)) { return $parsed }
    return $null
}

# The folder the apphost of a framework-dependent app takes the runtimes from: the registered install location of this
# architecture, else <Program Files>\dotnet.
function Get-AuditusDotnetRoot([string]$Rid) {
    $architecture = Get-AuditusArchitecture $Rid
    $registered = (Get-ItemProperty -Path "HKLM:\SOFTWARE\dotnet\Setup\InstalledVersions\$architecture" -Name 'InstallLocation' -ErrorAction SilentlyContinue).InstallLocation
    if ($registered -and (Test-Path -LiteralPath $registered)) { return $registered.TrimEnd([char]92) }
    return (Join-Path (Get-AuditusProgramFilesFolder) 'dotnet')
}

# The frameworks (name -> minimum) that have no installed version of the same major version at or above the minimum.
function Get-AuditusMissingRuntimes([string]$DotnetRoot, [hashtable]$Minimums) {
    $missing = @{}
    foreach ($name in $Minimums.Keys) {
        $minimum = ConvertTo-AuditusRuntimeVersion $Minimums[$name]
        if (-not $minimum) { throw "'$($Minimums[$name])' is no runtime version." }
        $folder = Join-Path $DotnetRoot "shared\$name"
        $found = $false
        if (Test-Path -LiteralPath $folder) {
            foreach ($directory in Get-ChildItem -LiteralPath $folder -Directory) {
                $installed = ConvertTo-AuditusRuntimeVersion $directory.Name
                if ($installed -and $installed.Major -eq $minimum.Major -and $installed -ge $minimum) { $found = $true }
            }
        }
        if (-not $found) { $missing[$name] = $Minimums[$name] }
    }
    return $missing
}

# The higher of two minimum versions as text (the bundle's runtimeconfig minimum, or a pin of the setup).
function Select-AuditusHigherVersion([string]$First, [string]$Second) {
    if (-not $Second) { return $First }
    if ((ConvertTo-AuditusRuntimeVersion $Second) -gt (ConvertTo-AuditusRuntimeVersion $First)) { return $Second }
    return $First
}

# PE machine of a file as a runtime identifier; throws when it is no PE file or an unsupported machine (origin: Install-Klacks.ps1
# Read-PeMachine, reading the file instead of a ZIP entry).
function Get-AuditusPeRid([string]$Path) {
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $header = New-Object byte[] $AuditusPeHeaderBytes
        $read = 0
        while ($read -lt $header.Length) {
            $count = $stream.Read($header, $read, $header.Length - $read)
            if ($count -le 0) { break }
            $read += $count
        }
    }
    finally {
        $stream.Dispose()
    }
    if ($read -lt 64 -or $header[0] -ne 0x4D -or $header[1] -ne 0x5A) { throw "'$Path' is not a Windows program file." }
    $peOffset = [BitConverter]::ToInt32($header, 0x3C)
    if ($peOffset -le 0 -or $peOffset + 6 -gt $read -or [BitConverter]::ToUInt32($header, $peOffset) -ne 0x4550) {
        throw "'$Path' is not a Windows program file."
    }
    $machine = [int][BitConverter]::ToUInt16($header, $peOffset + 4)
    if (-not $AuditusPeMachines.ContainsKey($machine)) { throw ("'{0}' has the unsupported machine type 0x{1:X4}." -f $Path, $machine) }
    return $AuditusPeMachines[$machine]
}

# The runtime identifier of this PC's processor (Win32_Processor reports the real processor, also from an emulated process).
function Get-AuditusProcessorRid {
    $architecture = [int](Get-CimInstance Win32_Processor | Select-Object -First 1).Architecture
    if (-not $AuditusProcessorArchitectures.ContainsKey($architecture)) { return "unsupported ($architecture)" }
    return $AuditusProcessorArchitectures[$architecture]
}

# The process that listens on a TCP port as @{ Id; Name; Path }, or $null when nobody listens.
function Get-AuditusPortOwner([int]$Port) {
    $connection = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $connection) { return $null }
    $process = Get-Process -Id $connection.OwningProcess -ErrorAction SilentlyContinue
    $path = $null
    if ($process) { try { $path = $process.Path } catch { } }
    $name = 'unknown'
    if ($process) { $name = $process.ProcessName }
    return [pscustomobject]@{ Id = [int]$connection.OwningProcess; Name = $name; Path = $path }
}

# Why Auditus cannot take a port, as @{ Port; Reserved; Id; Name }: another program listens on it (Reserved false, its process id and
# name) or Windows refuses to bind it (Reserved true, e.g. a Hyper-V or WSL excluded range). $null when the port is free or held by
# Auditus itself (the process of the named service, or a program below the program folder). Used by Install-Auditus.ps1 and, before
# the setup changes anything, by Test-AuditusSetupPorts.ps1.
function Get-AuditusPortProblem([int]$Port, [string]$ServiceName, [string]$ProgramRoot) {
    $owner = Get-AuditusPortOwner $Port
    if ($owner) {
        $ownService = $owner.Id -eq (Get-AuditusServiceProcessId $ServiceName)
        $ownPath = $owner.Path -and $owner.Path.StartsWith($ProgramRoot.TrimEnd([char]92) + [char]92, [StringComparison]::OrdinalIgnoreCase)
        if ($ownService -or $ownPath) { return $null }
        return [pscustomobject]@{ Port = $Port; Reserved = $false; Id = $owner.Id; Name = $owner.Name }
    }
    if (Test-AuditusPortFree $Port) { return $null }
    return [pscustomobject]@{ Port = $Port; Reserved = $true; Id = 0; Name = '' }
}

# Free = nobody listens on it and it can be bound (Hyper-V/WSL excluded port ranges refuse the bind without a listener).
# Origin: Install-Klacks.ps1 Test-PortFree.
function Test-AuditusPortFree([int]$Port) {
    if (Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue) { return $false }
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $Port)
    try { $listener.Start(); return $true } catch { return $false } finally { $listener.Stop() }
}

function Select-AuditusFreePort([int]$FirstPort, [int]$Count) {
    for ($port = $FirstPort; $port -lt $FirstPort + $Count; $port++) {
        if (Test-AuditusPortFree $port) { return $port }
    }
    throw "No free port for PostgreSQL between $FirstPort and $($FirstPort + $Count - 1)."
}

# The process id of a running service, or 0.
function Get-AuditusServiceProcessId([string]$ServiceName) {
    $service = Get-CimInstance Win32_Service -Filter "Name='$ServiceName'" -ErrorAction SilentlyContinue
    if ($service) { return [int]$service.ProcessId }
    return 0
}

# True only when the service runs and every listener on the port (any address) is its process: another program that took the port
# first (port squatting) must never get the setup code. Needs no administrator rights.
function Test-AuditusPortHeldByService([int]$Port, [string]$ServiceName) {
    $servicePid = Get-AuditusServiceProcessId $ServiceName
    if ($servicePid -le 0) { return $false }
    $listeners = @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue)
    if ($listeners.Count -eq 0) { return $false }
    foreach ($listener in $listeners) {
        if ([int]$listener.OwningProcess -ne $servicePid) { return $false }
    }
    return $true
}

# Port of an existing cluster (last "port =" line of postgresql.conf), or $null. Origin: Install-Klacks.ps1 Get-ClusterPort.
function Get-AuditusClusterPort([string]$DataDirectory) {
    $conf = Join-Path $DataDirectory 'postgresql.conf'
    if (-not (Test-Path -LiteralPath $conf)) { return $null }
    $port = $null
    foreach ($line in Get-Content -LiteralPath $conf) {
        if ($line -match '^\s*port\s*=\s*(\d+)') { $port = [int]$Matches[1] }
    }
    return $port
}

# Major version a cluster was created with, or $null without a cluster. Origin: Install-Klacks.ps1 Get-ClusterMajor.
function Get-AuditusClusterMajor([string]$DataDirectory) {
    $versionFile = Join-Path $DataDirectory 'PG_VERSION'
    if (-not (Test-Path -LiteralPath $versionFile)) { return $null }
    $text = "$(Get-Content -LiteralPath $versionFile -TotalCount 1)".Trim()
    if ($text -notmatch '^\d+$') { throw "Unexpected content '$text' in '$versionFile'." }
    return [int]$text
}

# Major version of the PostgreSQL binaries, read from the version resource of postgres.exe (works before the Visual C++ runtime is
# installed, unlike running the binary). Origin: Install-Klacks.ps1 Get-PostgresBinaryMajor.
function Get-AuditusPostgresBinaryMajor([string]$BinDirectory) {
    $postgresExe = Join-Path $BinDirectory 'postgres.exe'
    if (-not (Test-Path -LiteralPath $postgresExe)) { throw "postgres.exe is missing below '$BinDirectory'." }
    $major = (Get-Item -LiteralPath $postgresExe).VersionInfo.ProductMajorPart
    if (-not $major) { throw "Cannot read the PostgreSQL version of '$postgresExe'." }
    return [int]$major
}

function Test-AuditusVcRuntime([string]$Rid) {
    $architecture = Get-AuditusArchitecture $Rid
    foreach ($root in $AuditusVcRuntimeKeyRoots) {
        $entry = Get-ItemProperty -Path (Join-Path $root $architecture) -ErrorAction SilentlyContinue
        if ($entry -and $entry.Installed -eq 1) { return $true }
    }
    return $false
}

# Throws unless the file is a Visual C++ redistributable (its original file name) with a valid Authenticode signature whose signer
# is Microsoft Corporation (the simple name of the certificate, not a part of its subject).
function Assert-AuditusVcRedistSignature([string]$Path) {
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid') { throw "'$Path' has no valid signature ($($signature.Status)); it was not run." }
    $signer = $signature.SignerCertificate.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false)
    if ($signer -ne $AuditusMicrosoftPublisher) { throw "'$Path' is signed by '$signer', not by $AuditusMicrosoftPublisher; it was not run." }
    $original = (Get-Item -LiteralPath $Path).VersionInfo.OriginalFilename
    if (-not $original -or -not $original.StartsWith($AuditusVcRedistOriginalName, [StringComparison]::OrdinalIgnoreCase)) {
        throw "'$Path' is no Visual C++ redistributable (original name '$original'); it was not run."
    }
}

# A random secret of the given number of bytes, base64 without the characters that need quoting in a connection string.
function New-AuditusSecret([int]$Bytes) {
    $buffer = New-Object byte[] $Bytes
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($buffer) } finally { $generator.Dispose() }
    return [Convert]::ToBase64String($buffer).Replace('+', 'A').Replace('/', 'B').Replace('=', '')
}

# Writes a self-signed RSA certificate with its private key as a password-protected PKCS#12 file, the key ring certificate of
# Security:KeyRingCertificatePath (subject, key size as deploy/create-keyring-certificate.sh; origin of the code:
# Install-Klacks.ps1 New-DataProtectionCertificate, written to a file instead of base64).
function New-AuditusKeyRingCertificate([string]$Path, [string]$Password) {
    $rsa = [System.Security.Cryptography.RSA]::Create($AuditusCertificateKeyBits)
    try {
        $request = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest(
            $AuditusCertificateSubject, $rsa,
            [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $certificate = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1), [DateTimeOffset]::UtcNow.AddYears($AuditusCertificateValidYears))
        try {
            $pfx = $certificate.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $Password)
        }
        finally {
            $certificate.Dispose()
        }
    }
    finally {
        $rsa.Dispose()
    }
    [System.IO.File]::WriteAllBytes($Path, $pfx)
}

# Writes a secret file (key-per-file): the value alone, ASCII, no line break.
function Write-AuditusSecretFile([string]$Path, [string]$Value) {
    [System.IO.File]::WriteAllText($Path, $Value, (New-Object System.Text.ASCIIEncoding))
}

# The value of one key of a connection string ("Password", "Port", ...), or $null.
function Get-AuditusConnectionValue([string]$ConnectionString, [string]$Key) {
    $builder = New-Object System.Data.Common.DbConnectionStringBuilder
    $builder.set_ConnectionString($ConnectionString)
    if ($builder.ContainsKey($Key)) { return [string]$builder[$Key] }
    return $null
}

function New-AuditusConnectionString([int]$Port, [string]$Password) {
    return "Host=$AuditusLoopbackAddress;Port=$Port;Database=$AuditusDatabaseName;Username=$AuditusDatabaseUser;Password=$Password"
}

# Runs psql with the SQL on standard input (never on a command line other processes can read) and returns its exit code. What psql
# writes is printed with every secret replaced by ***: a failed statement makes psql echo the statement, and the installation
# report must never hold a password.
function Invoke-AuditusPsqlScript([string]$Psql, [string[]]$ArgumentList, [string]$Sql, [string[]]$Secrets) {
    $start = New-Object System.Diagnostics.ProcessStartInfo($Psql, ((@($ArgumentList) + @('-q', '-f', '-') | ForEach-Object { ConvertTo-AuditusQuotedArgument $_ }) -join ' '))
    $start.UseShellExecute = $false
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($start)
    try {
        $errorText = $process.StandardError.ReadToEndAsync()
        $outputText = $process.StandardOutput.ReadToEndAsync()
        $process.StandardInput.Write($Sql)
        $process.StandardInput.Close()
        $process.WaitForExit()
        foreach ($text in @($outputText.Result, $errorText.Result)) {
            foreach ($secret in $Secrets) { if ($secret) { $text = $text.Replace($secret, '***') } }
            if ($text.Trim()) { Write-Host $text.Trim() }
        }
        return $process.ExitCode
    }
    finally { $process.Dispose() }
}
