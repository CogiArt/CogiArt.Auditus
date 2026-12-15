// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Windows install scripts (installer package P3) as text, on every system: each script is plain ASCII without a byte order
/// mark (Windows PowerShell 5.1 reads a file without one in the ANSI code page) and starts with the copyright header; the names,
/// folders and ports of DistillInstallCommon.ps1 are the table of spec section 5 and agree with the API (listening port, speech
/// address, event log source, secret file names, path settings, health path); no script of the installing PC downloads, web requests
/// go only to the local health check; the install script sets every path the API
/// refuses relative under a service; the uninstaller never removes the event log source Klacks shares; the PostgreSQL pins are
/// complete. The Windows-only checks (parse under PowerShell 5.1, service SIDs, key ring certificate) are in
/// <see cref="WindowsInstallScriptsWindowsTests"/>.
/// </summary>
[TestFixture]
public partial class WindowsInstallScriptsGuardTests
{
    internal const string ScriptFolder = "deploy/windows";
    internal const string CommonScript = "DistillInstallCommon.ps1";
    private const string InstallScript = "Install-Distill.ps1";
    private const string UninstallScript = "Uninstall-Distill.ps1";
    internal const string PackageScript = "Install-DistillPackage.ps1";
    private const string PinFile = "postgres.json";
    private const string CopyrightHeader = "# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only";
    private const int AsciiLimit = 0x7F;
    private const int Sha256HexLength = 64;

    /// <summary>The scripts that download on purpose: they run on the build machine (or CI), never on the PC that installs.</summary>
    private static readonly string[] DownloadingScripts = ["Save-DistillPayload.ps1", "build-windows-bundle.ps1"];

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
        ["DistillFolderName"] = "KlacksDistill",
        ["DistillApiServiceName"] = "KlacksDistill",
        ["DistillPostgresServiceName"] = "KlacksDistillPostgres",
        ["DistillSttServiceName"] = "KlacksDistillStt",
        ["DistillUpdaterServiceName"] = "KlacksDistillUpdater",
        ["DistillHttpPort"] = "5080",
        ["DistillPostgresFirstPort"] = "5470",
        ["DistillSttPort"] = "5095",
        ["DistillLoopbackAddress"] = "127.0.0.1",
        ["DistillUpdaterEventSource"] = "Klacks.Distill.Updater",
        ["DistillDatabaseName"] = "distill",
        ["DistillDatabaseUser"] = "distill",
        ["DistillVersionsFolderName"] = "versions",
        ["DistillCurrentLinkName"] = "current",
        ["DistillPostgresFolderName"] = "pgsql",
        ["DistillConfigFolderName"] = "config",
        ["DistillSecretsFolderName"] = "secrets",
        ["DistillKeyRingFolderName"] = "keyring",
        ["DistillHelpersFolderName"] = "helpers",
        ["DistillLogsFolderName"] = "logs",
        ["DistillBackupsFolderName"] = "backups",
        ["DistillPgDataFolderName"] = "pgdata",
        ["DistillSttModelsFolderName"] = "stt-models",
    };

    internal static string ScriptPath(string name) =>
        Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptFolder, name);

    private static Dictionary<string, string> CommonValues() =>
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

        new Uri(settings.RootElement.GetProperty("Urls").GetString()!).Port.ToString().ShouldBe(values["DistillHttpPort"]);
        new Uri(SpeechServiceOptions.DefaultLocalSttUrl).Port.ToString().ShouldBe(values["DistillSttPort"]);
        values["DistillApiEventSource"].ShouldBe(typeof(Program).Assembly.GetName().Name);
        values["DistillConnectionStringSecret"].ShouldBe(EnvironmentKey(DistillDatabaseSetup.ConnectionSettingKey));
        values["DistillCertificatePasswordSecret"].ShouldBe(EnvironmentKey(DataProtectionSetup.CertificatePasswordKey));
        values["DistillHealthPath"].ShouldBe(HealthEndpoint.Path);
    }

    [Test]
    public void No_script_of_the_installing_pc_downloads_and_web_requests_go_only_to_the_local_health_check()
    {
        var common = File.ReadAllText(ScriptPath(CommonScript));
        common.ShouldContain("function Get-DistillBaseUrl { return \"http://${DistillLoopbackAddress}:$DistillHttpPort\" }", Case.Sensitive);
        common.ShouldContain("function Get-DistillHealthUrl { return (Get-DistillBaseUrl) + $DistillHealthPath }", Case.Sensitive);

        foreach (var name in InstallScripts().Where(name => !DownloadingScripts.Contains(Path.GetFileName(name))))
        {
            var script = File.ReadAllText(ScriptPath(name));
            DownloadCall().Matches(script).Select(match => match.Value).ShouldBeEmpty(name);
            var requests = WebRequest().Matches(script);
            requests.Count.ShouldBe(Regex.Count(script, "Invoke-WebRequest", RegexOptions.IgnoreCase), name + ": every web request names -Uri");
            foreach (Match request in requests)
            {
                request.Groups["uri"].Value.ShouldBe("(Get-DistillHealthUrl)", name);
            }
        }
    }

    [Test]
    public void The_install_script_sets_every_path_absolute_the_api_checks_under_a_service()
    {
        var script = File.ReadAllText(ScriptPath(InstallScript));

        foreach (var key in WindowsServicePathCheck.PathKeys.Where(key => !key.EndsWith(nameof(DeploymentOptions.SetupCodePath), StringComparison.Ordinal)))
        {
            script.ShouldContain($"\"{EnvironmentKey(key)}=$", Case.Sensitive, key);
        }

        script.ShouldContain($"\"{WindowsServicePathCheck.SecretsDirectoryVariable}=$", Case.Sensitive);
    }

    [Test]
    public void The_package_script_relaunches_elevated_with_every_parameter_waits_and_ends_with_the_exit_code()
    {
        var script = File.ReadAllText(ScriptPath(PackageScript));

        script.ShouldContain("ConvertTo-DistillRelaunchArguments $PSCommandPath $PSBoundParameters", Case.Sensitive);
        script.ShouldContain("-Verb RunAs -Wait -PassThru", Case.Sensitive);
        script.ShouldContain("exit $elevated.ExitCode", Case.Sensitive);
    }

    [Test]
    public void The_uninstaller_removes_only_the_event_sources_of_distill()
    {
        var line = RemovedSources().Match(File.ReadAllText(ScriptPath(UninstallScript)));

        line.Success.ShouldBeTrue();
        line.Groups["list"].Value.ShouldBe("$DistillApiEventSource, $DistillUpdaterEventSource");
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

    private static string EnvironmentKey(string configurationKey) => configurationKey.Replace(":", "__", StringComparison.Ordinal);

    [GeneratedRegex(@"^\$(?<name>Distill\w+) = '?(?<value>[^'\r\n]*?)'?\r?$", RegexOptions.Multiline)]
    private static partial Regex Assignment();

    [GeneratedRegex(
        @"-OutFile|DownloadFile|Invoke-RestMethod|Start-BitsTransfer|bitsadmin|WebClient|HttpClient|\b(?:curl|wget|iwr|irm)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex DownloadCall();

    [GeneratedRegex(@"Invoke-WebRequest\b[^\r\n]*?-Uri\s+(?<uri>\([^)]*\)|\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex WebRequest();

    [GeneratedRegex(@"^\$RemovedEventSources = @\((?<list>[^)]*)\)", RegexOptions.Multiline)]
    private static partial Regex RemovedSources();
}
