// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Controllers;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The Windows install scripts (installer package P3) as text, on every system: each script is plain ASCII without a byte order
/// mark (Windows PowerShell 5.1 reads a file without one in the ANSI code page) and starts with the copyright header; the names,
/// folders and ports of AuditusInstallCommon.ps1 are the table of spec section 5 and agree with the API (listening port, speech
/// address, event log source, secret file names, path settings, health path, session path, setup code file, shape and link); no script of
/// the installing PC downloads, web requests go only to the local health check and the session state; the install script sets every
/// path the API refuses relative under a service, turns the setup code on, gives the setup folder its rights and copies the scripts
/// needed later; the launcher elevates only its installed copy for the read grant, never with -PrintUrlOnly or when already elevated,
/// checks the SID (a user account) and administrator rights first in the grant mode, reads nothing before the service holds the port and
/// never starts a browser itself when elevated; the reset puts the setup folder back to its base rights; the scripts take their folders
/// from Windows, never from environment variables; the uninstaller never removes the event log source Klacks shares; the PostgreSQL pins are
/// complete. The Windows-only checks (parse under PowerShell 5.1, service SIDs, key ring certificate) are in
/// <see cref="WindowsInstallScriptsWindowsTests"/>.
/// </summary>
[TestFixture]
public partial class WindowsInstallScriptsGuardTests
{
    internal const string ScriptFolder = "deploy/windows";
    internal const string CommonScript = "AuditusInstallCommon.ps1";
    private const string InstallScript = "Install-Auditus.ps1";
    private const string UninstallScript = "Uninstall-Auditus.ps1";
    private const string ResetScript = "Reset-AuditusOwner.ps1";
    internal const string PackageScript = "Install-AuditusPackage.ps1";
    internal const string LauncherScript = "Open-Auditus.ps1";
    private const string PinFile = "postgres.json";
    private const string CopyrightHeader = "# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only";
    private const int AsciiLimit = 0x7F;
    private const int Sha256HexLength = 64;

    /// <summary>The scripts that download on purpose: they run on the build machine (or CI), never on the PC that installs.</summary>
    private static readonly string[] DownloadingScripts = ["Save-AuditusPayload.ps1", "build-windows-bundle.ps1", "Get-AuditusRuntimePin.ps1"];

    /// <summary>Every PowerShell script below the script folder (with ci/), as a path relative to it with forward slashes.</summary>
    internal static IReadOnlyList<string> InstallScripts()
    {
        var folder = ScriptPath(string.Empty);
        return Directory.EnumerateFiles(folder, "*.ps1", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static readonly Dictionary<string, string> SpecTable = new()
    {
        ["AuditusFolderName"] = "CogiArtAuditus",
        ["AuditusApiServiceName"] = "CogiArtAuditus",
        ["AuditusPostgresServiceName"] = "CogiArtAuditusPostgres",
        ["AuditusSttServiceName"] = "CogiArtAuditusStt",
        ["AuditusUpdaterServiceName"] = "CogiArtAuditusUpdater",
        ["AuditusHttpPort"] = "5080",
        ["AuditusPostgresFirstPort"] = "5470",
        ["AuditusSttPort"] = "5095",
        ["AuditusLoopbackAddress"] = "127.0.0.1",
        ["AuditusUpdaterEventSource"] = "CogiArt.Auditus.Updater",
        ["AuditusDatabaseName"] = "auditus",
        ["AuditusDatabaseUser"] = "auditus",
        ["AuditusVersionsFolderName"] = "versions",
        ["AuditusCurrentLinkName"] = "current",
        ["AuditusPostgresFolderName"] = "pgsql",
        ["AuditusConfigFolderName"] = "config",
        ["AuditusSecretsFolderName"] = "secrets",
        ["AuditusKeyRingFolderName"] = "keyring",
        ["AuditusHelpersFolderName"] = "helpers",
        ["AuditusLogsFolderName"] = "logs",
        ["AuditusBackupsFolderName"] = "backups",
        ["AuditusPgDataFolderName"] = "pgdata",
        ["AuditusSttModelsFolderName"] = "stt-models",
    };

    internal static string ScriptPath(string name) =>
        Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptFolder, name);

    internal static Dictionary<string, string> CommonValues() =>
        Assignment().Matches(File.ReadAllText(ScriptPath(CommonScript)))
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value);

    [Test]
    public void Every_install_script_is_ascii_without_a_byte_order_mark_and_starts_with_the_header()
    {
        var scripts = InstallScripts();
        scripts.ShouldContain(CommonScript);
        scripts.ShouldContain("Assert-PeMachine.ps1");
        foreach (var name in scripts)
        {
            var bytes = File.ReadAllBytes(ScriptPath(name));
            bytes.Where(value => value > AsciiLimit).ShouldBeEmpty(name);
            Encoding.ASCII.GetString(bytes).Split('\n')[0].TrimEnd('\r').ShouldBe(CopyrightHeader, name);
        }
    }

    [Test]
    public void The_names_folders_and_ports_are_the_table_of_the_spec()
    {
        var values = CommonValues();

        foreach (var (name, expected) in SpecTable)
        {
            values.ShouldContainKey(name);
            values[name].ShouldBe(expected, name);
        }
    }

    [Test]
    public void The_ports_event_source_and_secret_names_agree_with_the_api()
    {
        var values = CommonValues();
        var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "appsettings.json")));

        new Uri(settings.RootElement.GetProperty("Urls").GetString()!).Port.ToString().ShouldBe(values["AuditusHttpPort"]);
        new Uri(SpeechServiceOptions.DefaultLocalSttUrl).Port.ToString().ShouldBe(values["AuditusSttPort"]);
        values["AuditusApiEventSource"].ShouldBe(typeof(Program).Assembly.GetName().Name);
        values["AuditusConnectionStringSecret"].ShouldBe(EnvironmentKey(AuditusDatabaseSetup.ConnectionSettingKey));
        values["AuditusCertificatePasswordSecret"].ShouldBe(EnvironmentKey(DataProtectionSetup.CertificatePasswordKey));
        values["AuditusHealthPath"].ShouldBe(HealthEndpoint.Path);
        values["AuditusSessionPath"].ShouldBe("/" + typeof(SessionController).GetCustomAttribute<RouteAttribute>()!.Template);
        values["AuditusSetupOpenState"].ShouldBe(nameof(SessionState.SetupRequired));
        values["AuditusSetupCodeFileName"].ShouldBe(SetupCodeRules.FileName);
    }

    [Test]
    public void The_launcher_builds_the_setup_link_of_the_api_and_the_ui()
    {
        var values = CommonValues();
        var group = $"[{SetupCodeRules.Alphabet}]{{{SetupCodeRules.GroupLength}}}";
        var groups = SetupCodeRules.Length / SetupCodeRules.GroupLength;
        var appPaths = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "app-paths.constants.ts"));
        var codeConstants = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "setup-code.constants.ts"));

        values["AuditusSetupCodePattern"].ShouldBe($"^{group}({SetupCodeRules.GroupSeparator}{group}){{{groups - 1}}}\\z");
        appPaths.ShouldContain($"SETUP_URL = '{values["AuditusSetupPagePath"]}';");
        values["AuditusSetupCodeFragment"].ShouldBe("#" + FragmentKey().Match(codeConstants).Groups["key"].Value + "=");
    }

    [Test]
    public void The_launcher_reads_the_fields_the_session_state_sends()
    {
        var script = File.ReadAllText(ScriptPath(LauncherScript));

        script.ShouldContain($"$state.{JsonNamingPolicy.CamelCase.ConvertName(nameof(SessionStateResponse.State))} -eq $AuditusSetupOpenState", Case.Sensitive);
        script.ShouldContain($"$state.{JsonNamingPolicy.CamelCase.ConvertName(nameof(SessionStateResponse.SetupCodeRequired))}", Case.Sensitive);
    }

    [Test]
    public void No_script_of_the_installing_pc_downloads_and_web_requests_go_only_to_the_local_health_check()
    {
        var common = File.ReadAllText(ScriptPath(CommonScript));
        common.ShouldContain("function Get-AuditusBaseUrl { return \"http://${AuditusLoopbackAddress}:$AuditusHttpPort\" }", Case.Sensitive);
        common.ShouldContain("function Get-AuditusHealthUrl { return (Get-AuditusBaseUrl) + $AuditusHealthPath }", Case.Sensitive);
        common.ShouldContain("function Get-AuditusSessionUrl { return (Get-AuditusBaseUrl) + $AuditusSessionPath }", Case.Sensitive);

        foreach (var name in InstallScripts().Where(name => !DownloadingScripts.Contains(Path.GetFileName(name))))
        {
            var script = File.ReadAllText(ScriptPath(name));
            DownloadCall().Matches(script).Select(match => match.Value).ShouldBeEmpty(name);
            var requests = WebRequest().Matches(script);
            requests.Count.ShouldBe(Regex.Count(script, "Invoke-WebRequest", RegexOptions.IgnoreCase), name + ": every web request names -Uri");
            foreach (Match request in requests)
            {
                request.Groups["uri"].Value.ShouldBeOneOf(["(Get-AuditusHealthUrl)", "(Get-AuditusSessionUrl)"], name);
            }
        }
    }

    [Test]
    public void The_install_script_sets_every_path_absolute_the_api_checks_under_a_service()
    {
        var script = File.ReadAllText(ScriptPath(InstallScript));

        foreach (var key in WindowsServicePathCheck.PathKeys)
        {
            script.ShouldContain($"\"{EnvironmentKey(key)}=$", Case.Sensitive, key);
        }

        script.ShouldContain($"\"{WindowsServicePathCheck.SecretsDirectoryVariable}=$", Case.Sensitive);
    }

    [Test]
    public void The_install_script_turns_the_setup_code_on_secures_its_folder_and_copies_the_scripts_needed_later()
    {
        var script = File.ReadAllText(ScriptPath(InstallScript));
        var requireKey = EnvironmentKey($"{DeploymentOptions.SectionName}:{nameof(DeploymentOptions.RequireSetupCode)}");

        script.ShouldContain($"'{requireKey}=true'", Case.Sensitive);
        script.ShouldContain($"\"{EnvironmentKey($"{DeploymentOptions.SectionName}:{nameof(DeploymentOptions.SetupCodePath)}")}=$setupCodeFile\"", Case.Sensitive);
        script.ShouldContain("$sttModelDirectory, $setupDirectory)", Case.Sensitive);
        script.ShouldContain("$setupReaders = @(Get-AuditusGrantedUserSids $setupDirectory ($adminSids + $apiSid))", Case.Sensitive);
        script.ShouldContain("Set-AuditusSetupFolderAccess $setupDirectory $apiSid $setupReaders", Case.Sensitive);
        script.ShouldContain("if (-not (Test-AuditusUserAccount $SetupReaderSid))", Case.Sensitive);
        script.ShouldContain("foreach ($name in $AuditusInstalledScripts)", Case.Sensitive);
        InstalledScripts().ShouldContain(LauncherScript);
        InstalledScripts().ShouldContain(CommonScript);
        InstalledScripts().ShouldAllBe(name => File.Exists(ScriptPath(name)));
    }

    [Test]
    public void The_launcher_elevates_only_its_installed_copy_for_the_read_grant_and_never_with_print_url_only()
    {
        var script = File.ReadAllText(ScriptPath(LauncherScript));
        var grant = script[script.IndexOf("if ($GrantSetupRead) {", StringComparison.Ordinal)..script.IndexOf("# --- Open Auditus", StringComparison.Ordinal)];

        Regex.Count(script, "-Verb RunAs").ShouldBe(1);
        script.ShouldContain("$installed = Join-Path (Get-AuditusLayout).Scripts $AuditusLauncherScriptName", Case.Sensitive);
        script.ShouldContain("ConvertTo-AuditusRelaunchArguments $installed @{ GrantSetupRead = $Sid }", Case.Sensitive);
        script.ShouldContain("if ($read.Denied -and -not $PrintUrlOnly -and -not $elevated -and", Case.Sensitive);
        var sidCheck = grant.IndexOf("Test-AuditusUserAccount $GrantSetupRead", StringComparison.Ordinal);
        sidCheck.ShouldBeGreaterThanOrEqualTo(0);
        sidCheck.ShouldBeLessThan(grant.IndexOf("Test-AuditusAdministrator", StringComparison.Ordinal));
        grant.IndexOf("Test-AuditusAdministrator", StringComparison.Ordinal).ShouldBeLessThan(grant.IndexOf("Add-AuditusReadAccess", StringComparison.Ordinal));
        grant.ShouldNotContain("Start-AuditusBrowser");
        grant.ShouldNotContain("Start-Process");
        script.ShouldContain("$EdgeAppPathKey = 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\msedge.exe'", Case.Sensitive);
        script.ShouldContain("$EdgeAppSwitch = '--app='", Case.Sensitive);
    }

    [Test]
    public void The_launcher_reads_nothing_before_the_auditus_service_holds_the_port()
    {
        var script = File.ReadAllText(ScriptPath(LauncherScript));
        var main = script[script.IndexOf("# --- Open Auditus", StringComparison.Ordinal)..];
        var portCheck = main.IndexOf("if (-not (Test-AuditusPortHeldByService $AuditusHttpPort $AuditusApiServiceName)) {", StringComparison.Ordinal);

        portCheck.ShouldBeGreaterThanOrEqualTo(0);
        portCheck.ShouldBeLessThan(main.IndexOf("Get-AuditusSessionState", StringComparison.Ordinal));
        portCheck.ShouldBeLessThan(main.IndexOf("Read-SetupCode", StringComparison.Ordinal));
        main[portCheck..main.IndexOf("$state = ", StringComparison.Ordinal)].ShouldContain("exit $ExitFailed", Case.Sensitive);
        File.ReadAllText(ScriptPath(CommonScript))
            .ShouldContain("if ([int]$listener.OwningProcess -ne $servicePid) { return $false }", Case.Sensitive);
    }

    [Test]
    public void The_launcher_never_starts_edge_itself_when_it_runs_elevated()
    {
        var script = File.ReadAllText(ScriptPath(LauncherScript));
        var browser = script[script.IndexOf("function Start-AuditusBrowser", StringComparison.Ordinal)..script.IndexOf("function Show-AuditusProblem", StringComparison.Ordinal)];
        var main = script[script.IndexOf("# --- Open Auditus", StringComparison.Ordinal)..];
        var handOver = browser.IndexOf("if ($Elevated) {", StringComparison.Ordinal);
        var edge = browser.IndexOf("$EdgeAppPathKey", StringComparison.Ordinal);

        main.ShouldContain("$elevated = Test-AuditusAdministrator", Case.Sensitive);
        main.ShouldContain("Start-AuditusBrowser $url $elevated", Case.Sensitive);
        handOver.ShouldBeGreaterThanOrEqualTo(0);
        handOver.ShouldBeLessThan(edge);
        browser[handOver..edge].ShouldContain("'explorer.exe'", Case.Sensitive);
        browser[handOver..edge].ShouldContain("return", Case.Sensitive);
    }

    [Test]
    public void The_owner_reset_puts_the_setup_folder_back_to_its_base_rights()
    {
        var script = File.ReadAllText(ScriptPath(ResetScript));
        var common = File.ReadAllText(ScriptPath(CommonScript));

        common.ShouldContain(
            "Set-AuditusDirectoryAccess $Path @($AuditusLocalSystemSid, $AuditusAdministratorsSid) $ReaderSids @($ApiSid)", Case.Sensitive);
        script.ShouldContain("Set-AuditusSetupFolderAccess $layout.Setup (Get-AuditusServiceSid $AuditusApiServiceName) $setupReaders", Case.Sensitive);
        script.ShouldContain("if (-not (Test-AuditusUserAccount $SetupReaderSid))", Case.Sensitive);
        common.ShouldContain("return ((Get-AuditusSidUse $Sid) -eq $AuditusSidTypeUser)", Case.Sensitive);
        script.IndexOf("Set-AuditusSetupFolderAccess", StringComparison.Ordinal).ShouldBeLessThan(script.IndexOf("$service.Start()", StringComparison.Ordinal));
    }

    [Test]
    public void The_scripts_take_their_folders_from_windows_never_from_environment_variables()
    {
        foreach (var name in InstallScripts())
        {
            FolderVariable().Matches(File.ReadAllText(ScriptPath(name))).Select(match => match.Value).ShouldBeEmpty(name);
        }

        var common = File.ReadAllText(ScriptPath(CommonScript));
        common.ShouldContain("[Environment]::GetFolderPath('ProgramFiles')", Case.Sensitive);
        common.ShouldContain("[Environment]::GetFolderPath('CommonApplicationData')", Case.Sensitive);
        common.ShouldContain("if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) {", Case.Sensitive);
    }

    [Test]
    public void The_package_script_relaunches_elevated_with_every_parameter_waits_and_ends_with_the_exit_code()
    {
        var script = File.ReadAllText(ScriptPath(PackageScript));

        script.ShouldContain("ConvertTo-AuditusRelaunchArguments $PSCommandPath $PSBoundParameters", Case.Sensitive);
        script.ShouldContain("-Verb RunAs -Wait -PassThru", Case.Sensitive);
        script.ShouldContain("exit $elevated.ExitCode", Case.Sensitive);
    }

    [Test]
    public void The_uninstaller_removes_only_the_event_sources_of_auditus()
    {
        var line = RemovedSources().Match(File.ReadAllText(ScriptPath(UninstallScript)));

        line.Success.ShouldBeTrue();
        line.Groups["list"].Value.ShouldBe("$AuditusApiEventSource, $AuditusUpdaterEventSource");
    }

    [Test]
    public void The_postgres_pins_name_version_19_for_both_targets_with_a_sha256_over_https()
    {
        using var pins = JsonDocument.Parse(File.ReadAllText(ScriptPath(PinFile)));

        pins.RootElement.GetProperty("major").GetInt32().ShouldBe(19);
        foreach (var rid in new[] { "win-x64", "win-arm64" })
        {
            var pin = pins.RootElement.GetProperty(rid);
            pin.GetProperty("url").GetString()!.ShouldStartWith("https://");
            pin.GetProperty("sha256").GetString()!.ShouldMatch($"^[0-9a-f]{{{Sha256HexLength}}}$");
        }
    }

    private static List<string> InstalledScripts()
    {
        var line = InstalledScriptList().Match(File.ReadAllText(ScriptPath(CommonScript)));
        line.Success.ShouldBeTrue();
        var values = CommonValues();
        return line.Groups["list"].Value.Split(',', StringSplitOptions.TrimEntries)
            .Select(item => item.StartsWith('$') ? values[item[1..]] : QuotedName().Match(item).Groups[1].Value)
            .ToList();
    }

    private static string EnvironmentKey(string configurationKey) => configurationKey.Replace(":", "__", StringComparison.Ordinal);

    [GeneratedRegex(@"^\$(?<name>Auditus\w+) = '?(?<value>[^'\r\n]*?)'?\r?$", RegexOptions.Multiline)]
    private static partial Regex Assignment();

    [GeneratedRegex(
        @"-OutFile|DownloadFile|Invoke-RestMethod|Start-BitsTransfer|bitsadmin|WebClient|HttpClient|\b(?:curl|wget|iwr|irm)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex DownloadCall();

    [GeneratedRegex(@"Invoke-WebRequest\b[^\r\n]*?-Uri\s+(?<uri>\([^)]*\)|\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex WebRequest();

    [GeneratedRegex(@"^\$RemovedEventSources = @\((?<list>[^)]*)\)", RegexOptions.Multiline)]
    private static partial Regex RemovedSources();

    [GeneratedRegex(@"^\$AuditusInstalledScripts = @\((?<list>[^)]*)\)", RegexOptions.Multiline)]
    private static partial Regex InstalledScriptList();

    [GeneratedRegex(@"\$env:(ProgramFiles|ProgramData|SystemRoot|windir|ProgramW6432|CommonProgramFiles)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FolderVariable();

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex QuotedName();

    [GeneratedRegex(@"SETUP_CODE_FRAGMENT_KEY = '(?<key>[a-z]+)';")]
    private static partial Regex FragmentKey();
}
