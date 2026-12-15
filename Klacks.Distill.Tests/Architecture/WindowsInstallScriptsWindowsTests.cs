// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.Versioning;
using Klacks.Distill.Api.Infrastructure.Security;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Windows install scripts under Windows PowerShell 5.1 (powershell.exe, the PowerShell of every Windows PC): every script parses;
/// the service SIDs the scripts grant rights to equal what Windows derives (<c>sc.exe showsid</c>); the key ring certificate the
/// installer writes is loaded by the API's own check; the runtime detection accepts the same major version at or above the minimum and
/// nothing else; the elevation relaunch of the package script hands every parameter over unchanged. Only functions of DistillInstallCommon.ps1 run, which change nothing on the machine; values go in through
/// environment variables, never through the command text.
/// </summary>
[TestFixture]
[Platform(Include = "Win")]
[SupportedOSPlatform("windows")]
public class WindowsInstallScriptsWindowsTests
{
    private const string WindowsPowerShell = "powershell.exe";
    private const string ValueVariable = "DISTILL_TEST_VALUE";
    private const string SecondValueVariable = "DISTILL_TEST_SECOND_VALUE";
    private const int TimeoutMilliseconds = 60_000;

    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-install-scripts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Every_install_script_parses_under_windows_powershell_5_1()
    {
        var errors = RunPowerShell(
            "$e = $null; $t = $null; " +
            "[void][System.Management.Automation.Language.Parser]::ParseFile($env:DISTILL_TEST_VALUE, [ref]$t, [ref]$e); " +
            "'{0}|{1}' -f $PSVersionTable.PSVersion.Major, $e.Count",
            WindowsInstallScriptsGuardTests.InstallScripts().Select(WindowsInstallScriptsGuardTests.ScriptPath).ToArray());

        errors.ShouldAllBe(line => line == "5|0");
    }

    [TestCase("KlacksDistill")]
    [TestCase("KlacksDistillStt")]
    public void The_service_sid_of_the_scripts_is_the_one_windows_derives(string serviceName)
    {
        var computed = RunCommon("Get-DistillServiceSid $env:DISTILL_TEST_VALUE", serviceName).Single();
        var shown = RunProcess("sc.exe", $"showsid {serviceName}", new Dictionary<string, string>());

        shown.ShouldContain(line => line.TrimEnd().EndsWith(" " + computed, StringComparison.Ordinal));
    }

    [Test]
    public void The_key_ring_certificate_of_the_installer_is_accepted_by_the_api()
    {
        var path = Path.Combine(_folder, "keyring-certificate.pfx");
        var password = RunCommon(
            "$p = New-DistillSecret 32; New-DistillKeyRingCertificate $env:DISTILL_TEST_VALUE $p; $p", path).Single();

        using var certificate = KeyRingProtectionCheck.Load(path, password);

        certificate.ShouldNotBeNull();
        certificate.HasPrivateKey.ShouldBeTrue();
        KeyRingProtectionCheck.Load(path, password + "x").ShouldBeNull();
    }

    [Test]
    public void The_package_relaunch_hands_every_parameter_over_unchanged()
    {
        var output = RunCommon(
            "$f = $env:DISTILL_TEST_VALUE; $echo = Join-Path $f 'echo.ps1'; " +
            "$ast = [System.Management.Automation.Language.Parser]::ParseFile($env:DISTILL_TEST_SECOND_VALUE, [ref]$null, [ref]$null); " +
            "'parameters=' + $ast.ParamBlock.Parameters.Count; " +
            "Set-Content -LiteralPath $echo -Value ($ast.ParamBlock.Extent.Text + [Environment]::NewLine + " +
            "'$PSBoundParameters.Keys | Sort-Object | ForEach-Object { $_ + ''='' + $PSBoundParameters[$_] }'); " +
            "$b = @{ Unattended = [switch]$true; ReportPath = (Join-Path $f 'report folder\\'); StatusFile = ('s' + [char]34 + 'q'); " +
            "HealthTimeoutSeconds = 7; RuntimeMinimum = '10.0.16' }; $o = Join-Path $f 'out.txt'; " +
            "$p = Start-Process powershell.exe -ArgumentList (ConvertTo-DistillRelaunchArguments $echo $b) -Wait -PassThru -NoNewWindow " +
            "-RedirectStandardOutput $o; Get-Content -LiteralPath $o; 'exit=' + $p.ExitCode",
            _folder, WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.PackageScript));

        output.ShouldBe(
        [
            "parameters=5",
            "HealthTimeoutSeconds=7",
            "ReportPath=" + Path.Combine(_folder, "report folder") + Path.DirectorySeparatorChar,
            "RuntimeMinimum=10.0.16",
            "StatusFile=s\"q",
            "Unattended=True",
            "exit=0",
        ]);
    }

    [TestCase("10.0.3", "10.0.2", "0")]
    [TestCase("10.0.3", "10.0.3", "0")]
    [TestCase("10.0.3", "10.0.4", "1")]
    [TestCase("11.0.0", "10.0.0", "1")]
    [TestCase("10.0.0-rc.2.25502.107", "10.0.0", "0")]
    public void The_runtime_detection_wants_the_same_major_version_at_or_above_the_minimum(string installed, string minimum, string missing)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "shared", "Microsoft.NETCore.App", installed));

        RunCommon(
            "(Get-DistillMissingRuntimes $env:DISTILL_TEST_VALUE @{ 'Microsoft.NETCore.App' = $env:DISTILL_TEST_SECOND_VALUE }).Count",
            _folder, minimum).Single().ShouldBe(missing);
    }

    private static string[] RunCommon(string command, string value, string secondValue = "") =>
        RunPowerShell(
            $". '{WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.CommonScript)}'; {command}",
            [value], secondValue);

    private static string[] RunPowerShell(string command, string[] values, string secondValue = "") =>
        values.SelectMany(value => RunProcess(
                WindowsPowerShell,
                $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command.Replace("\"", "\\\"")}\"",
                new Dictionary<string, string> { [ValueVariable] = value, [SecondValueVariable] = secondValue }))
            .ToArray();

    private static string[] RunProcess(string fileName, string arguments, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(fileName, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeoutMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{fileName} did not end within {TimeoutMilliseconds} ms and was ended.");
        }

        Task.WaitAll(output, error);
        process.ExitCode.ShouldBe(0, error.Result);
        return output.Result.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
