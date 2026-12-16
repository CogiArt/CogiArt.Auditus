# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# CI only: checks the first-setup path of a fresh installation by the setup (spec section 6). The API runs with RequireSetupCode: the
# anonymous session state says SetupRequired with setupCodeRequired, the code file exists and has the shape of a setup code; the setup
# folder grants SYSTEM and the Administrators full control, the API's account modify and nobody else anything but read for the
# installing user (when that account is a person's account; Test-DistillUserAccount); the launcher with -PrintUrlOnly prints
# /setup#code=<the code of the file>. The Start menu entry runs the 64-bit conhost.exe of System32 with --headless and the 64-bit
# Windows PowerShell on the installed launcher, is not marked "run as administrator", and its command line with -PrintUrlOnly ends
# with exit code 0. Whether conhost --headless hides every window cannot be seen on a runner (open, P11).
#
# Windows PowerShell 5.1 compatible on purpose.

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillSetupCi.ps1')

$LinkFlagsOffset = 0x14
$RunAsUserFlag = 0x00002000
$LauncherTimeoutSeconds = 300
$ReadRights = [System.Security.AccessControl.FileSystemRights]::ReadAndExecute
$ModifyRights = [System.Security.AccessControl.FileSystemRights]::Modify
$FullRights = [System.Security.AccessControl.FileSystemRights]::FullControl

$layout = Get-DistillLayout
$response = Invoke-WebRequest -UseBasicParsing -Uri (Get-DistillSessionUrl)
$content = $response.Content
if ($content -is [byte[]]) { $content = [System.Text.Encoding]::UTF8.GetString($content) }
$state = $content | ConvertFrom-Json
if ($state.state -ne $DistillSetupOpenState) { throw "The session state is '$($state.state)', expected $DistillSetupOpenState." }
if ($state.setupCodeRequired -ne $true) { throw 'The session state does not ask for the setup code (RequireSetupCode is not active).' }

if (-not (Test-Path -LiteralPath $layout.SetupCode)) { throw "The setup code file $($layout.SetupCode) is missing." }
$code = [System.IO.File]::ReadAllText($layout.SetupCode).Trim()
if ($code -cnotmatch $DistillSetupCodePattern) { throw 'The setup code file does not hold a setup code.' }

$expected = @{ $DistillLocalSystemSid = $FullRights; $DistillAdministratorsSid = $FullRights; (Get-DistillServiceSid $DistillApiServiceName) = $ModifyRights }
$installingSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
if (Test-DistillUserAccount $installingSid) { $expected[$installingSid] = $ReadRights }
$rules = @((Get-Acl -LiteralPath $layout.Setup).GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]))
foreach ($rule in $rules) {
    $sid = $rule.IdentityReference.Value
    if (-not $expected.ContainsKey($sid)) { throw "The setup folder grants rights to $sid." }
    if ($rule.AccessControlType -ne 'Allow') { throw "The setup folder has a deny entry for $sid." }
    if (($rule.FileSystemRights -band $expected[$sid]) -ne $expected[$sid]) { throw "$sid has $($rule.FileSystemRights) on the setup folder, expected $($expected[$sid])." }
    if ($expected[$sid] -eq $ReadRights -and ($rule.FileSystemRights -band $ModifyRights) -eq $ModifyRights) { throw "$sid may change the setup folder." }
}
foreach ($sid in $expected.Keys) {
    if (-not ($rules | Where-Object { $_.IdentityReference.Value -eq $sid })) { throw "The setup folder grants nothing to $sid." }
}
Write-Host "Setup folder rights as decided (reader: $(if ($expected.ContainsKey($installingSid)) { $installingSid } else { 'none, the runner account is no person account' }))."

$launcher = Join-Path $layout.Scripts $DistillLauncherScriptName
$url = & (Get-DistillWindowsPowerShell) -NoProfile -ExecutionPolicy Bypass -File $launcher -PrintUrlOnly
if ($LASTEXITCODE -ne 0) { throw "The launcher exited with $LASTEXITCODE." }
$wanted = (Get-DistillBaseUrl) + $DistillSetupPagePath + $DistillSetupCodeFragment + $code
if ("$url".Trim() -cne $wanted) { throw 'The launcher does not print the setup link with the code of the file.' }
Write-Host 'The launcher prints /setup#code=<code of the file>.'

$shortcutPath = Get-DistillCiShortcutPath
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
$system = [Environment]::GetFolderPath('System')
$conhost = Join-Path $system 'conhost.exe'
if ($shortcut.TargetPath -ne $conhost) { throw "The Start menu entry runs '$($shortcut.TargetPath)', expected $conhost." }
if (-not (Test-Path -LiteralPath $conhost)) { throw "$conhost is missing." }
$wantedArguments = '--headless "' + (Get-DistillWindowsPowerShell) + '" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + $launcher + '"'
if ($shortcut.Arguments -ne $wantedArguments) { throw "The Start menu entry has the arguments '$($shortcut.Arguments)', expected '$wantedArguments'." }
$linkFlags = [BitConverter]::ToUInt32([System.IO.File]::ReadAllBytes($shortcutPath), $LinkFlagsOffset)
if (($linkFlags -band $RunAsUserFlag) -ne 0) { throw 'The Start menu entry is marked "run as administrator".' }
$exitCode = Invoke-DistillCiProcess $conhost @($shortcut.Arguments, '-PrintUrlOnly') $LauncherTimeoutSeconds
if ($exitCode -ne 0) { throw "The command line of the Start menu entry with -PrintUrlOnly exited with $exitCode." }
Write-Host "The Start menu entry runs $conhost $($shortcut.Arguments)."
