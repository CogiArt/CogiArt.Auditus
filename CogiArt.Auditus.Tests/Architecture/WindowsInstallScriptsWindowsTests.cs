// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using CogiArt.Auditus.Api.Infrastructure.Security;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The Windows install scripts under Windows PowerShell 5.1 (powershell.exe, the PowerShell of every Windows PC): every script parses;
/// the service SIDs the scripts grant rights to equal what Windows derives (<c>sc.exe showsid</c>); the key ring certificate the
/// installer writes is loaded by the API's own check; the runtime detection accepts the same major version at or above the minimum and
/// nothing else; the elevation relaunch of the package script hands every parameter over unchanged; only a person's account SID passes the
/// check of the setup read grant, the grant reaches the code file already there and a code renewed later through a temporary file, and a
/// re-run finds it again; Windows names the runner's own SID a user and a group of the same domain not; the port check accepts a port only
/// when every listener is the process of the named service; a 32-bit PowerShell is refused before it acts on the wrong program folder;
/// the launcher builds the setup link only from a well-formed code and refuses a grant for anything but a user SID; the port check of
/// the setup names the program that holds port 5080 and says "in use" in its exit code; the runtime check of the setup measures against
/// the minimums of RELEASE and lists the missing frameworks. Only functions of AuditusInstallCommon.ps1 run, which change nothing on the machine; values go in through
/// environment variables, never through the command text.
/// </summary>
[TestFixture]
[Platform(Include = "Win")]
[SupportedOSPlatform("windows")]
public class WindowsInstallScriptsWindowsTests
{
    private const string WindowsPowerShell = "powershell.exe";
    /// <summary>A PowerShell 7 parent (the CI shell) leaves its module folders here; Windows PowerShell 5.1 then fails to load Get-Acl.</summary>
    private const string InheritedModulePathVariable = "PSModulePath";
    private const string ValueVariable = "AUDITUS_TEST_VALUE";
    private const string SecondValueVariable = "AUDITUS_TEST_SECOND_VALUE";
    private const int TimeoutMilliseconds = 60_000;
    private const string SetupPortCheckScript = "Test-AuditusSetupPorts.ps1";
    private const string SetupRuntimeCheckScript = "Test-AuditusSetupRuntime.ps1";
    private const string FutureRuntimeVersion = "99.0.0";
    private const int AuditusHttpPort = 5080;
    private const int CheckPassed = 0;
    private const int CheckFound = 1;
    private const int CheckFailed = 2;
    private const string GrantNeedsUserAccount = "-GrantSetupRead needs the SID of a user account.";
    private const string GrantNeedsAdministrator = "-GrantSetupRead needs administrator rights.";

    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-install-scripts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Every_install_script_parses_under_windows_powershell_5_1()
    {
        var errors = RunPowerShell(
            "$e = $null; $t = $null; " +
            "[void][System.Management.Automation.Language.Parser]::ParseFile($env:AUDITUS_TEST_VALUE, [ref]$t, [ref]$e); " +
            "'{0}|{1}' -f $PSVersionTable.PSVersion.Major, $e.Count",
            WindowsInstallScriptsGuardTests.InstallScripts().Select(WindowsInstallScriptsGuardTests.ScriptPath).ToArray());

        errors.ShouldAllBe(line => line == "5|0");
    }

    [TestCase("CogiArtAuditus")]
    [TestCase("CogiArtAuditusStt")]
    public void The_service_sid_of_the_scripts_is_the_one_windows_derives(string serviceName)
    {
        var computed = RunCommon("Get-AuditusServiceSid $env:AUDITUS_TEST_VALUE", serviceName).Single();
        var shown = RunProcess("sc.exe", $"showsid {serviceName}", new Dictionary<string, string>());

        shown.ShouldContain(line => line.TrimEnd().EndsWith(" " + computed, StringComparison.Ordinal));
    }

    [Test]
    public void The_key_ring_certificate_of_the_installer_is_accepted_by_the_api()
    {
        var path = Path.Combine(_folder, "keyring-certificate.pfx");
        var password = RunCommon(
            "$p = New-AuditusSecret 32; New-AuditusKeyRingCertificate $env:AUDITUS_TEST_VALUE $p; $p", path).Single();

        using var certificate = KeyRingProtectionCheck.Load(path, password);

        certificate.ShouldNotBeNull();
        certificate.HasPrivateKey.ShouldBeTrue();
        KeyRingProtectionCheck.Load(path, password + "x").ShouldBeNull();
    }

    [Test]
    public void The_package_relaunch_hands_every_parameter_over_unchanged()
    {
        var output = RunCommon(
            "$f = $env:AUDITUS_TEST_VALUE; $echo = Join-Path $f 'echo.ps1'; " +
            "$ast = [System.Management.Automation.Language.Parser]::ParseFile($env:AUDITUS_TEST_SECOND_VALUE, [ref]$null, [ref]$null); " +
            "'parameters=' + $ast.ParamBlock.Parameters.Count; " +
            "Set-Content -LiteralPath $echo -Value ($ast.ParamBlock.Extent.Text + [Environment]::NewLine + " +
            "'$PSBoundParameters.Keys | Sort-Object | ForEach-Object { $_ + ''='' + $PSBoundParameters[$_] }'); " +
            "$b = @{ Unattended = [switch]$true; ReportPath = (Join-Path $f 'report folder\\'); StatusFile = ('s' + [char]34 + 'q'); " +
            "HealthTimeoutSeconds = 7; RuntimeMinimum = '10.0.16' }; $o = Join-Path $f 'out.txt'; " +
            "$p = Start-Process powershell.exe -ArgumentList (ConvertTo-AuditusRelaunchArguments $echo $b) -Wait -PassThru -NoNewWindow " +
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

    [TestCase("S-1-5-21-1004336348-1177238915-682003330-1001", "True")]
    [TestCase("S-1-12-1-1234567890-1234567890-1234567890-1234567890", "True")]
    [TestCase("S-1-1-0", "False")]
    [TestCase("S-1-5-11", "False")]
    [TestCase("S-1-5-32-544", "False")]
    [TestCase("S-1-5-18", "False")]
    [TestCase("S-1-5-21-1-2-3", "False")]
    [TestCase("S-1-5-21-1-2-3-1000", "True")]
    [TestCase("S-1-5-21-1-2-3-999", "False")]
    [TestCase("S-1-5-21-1-2-3-500", "False")]
    [TestCase("S-1-5-21-1-2-3-513", "False")]
    [TestCase("S-1-5-21-1-2-3-1001\n", "False")]
    [TestCase("S-1-5-21-1-2-3-1001; whoami", "False")]
    [TestCase("S-1-5-21-1-2-3-123456789012345678901234", "False")]
    [TestCase("s-1-5-21-1-2-3-1001", "False")]
    public void Only_the_sid_of_a_persons_account_may_get_the_setup_read_grant(string sid, string expected)
    {
        RunCommon("Test-AuditusUserSid $env:AUDITUS_TEST_VALUE", sid).Single().ShouldBe(expected);
    }

    [Test]
    public void Windows_names_the_own_sid_a_user_and_a_group_of_the_same_domain_not()
    {
        var output = RunCommon(
            "$own = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value; " +
            "$group = ($own -replace '-[0-9]+$', '') + '-513'; " +
            "'own=' + (Get-AuditusSidUse $own); 'same=' + ((Test-AuditusUserAccount $own) -eq (Test-AuditusUserSid $own)); " +
            "'group=' + (Get-AuditusSidUse $group); " +
            "'administrators=' + (Get-AuditusSidUse 'S-1-5-32-544'); 'unknown=' + (Get-AuditusSidUse 'S-1-5-21-1-2-3-4000')",
            string.Empty);

        Assume.That(System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value, Does.StartWith("S-1-5-21-"), "the runner is no local or domain account");
        output.ShouldBe(["own=1", "same=True", "group=2", "administrators=4", "unknown=0"]);
    }

    [Test]
    public void The_port_counts_as_auditus_only_when_every_listener_is_the_process_of_the_service()
    {
        var output = RunCommon(
            "$l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0); $l.Start(); " +
            "try { $port = $l.LocalEndpoint.Port; " +
            "'foreign=' + (Test-AuditusPortHeldByService $port 'RpcEptMapper'); " +
            "'missing=' + (Test-AuditusPortHeldByService $port 'CogiArtAuditusNotInstalled') } finally { $l.Stop() }; " +
            "'free=' + (Test-AuditusPortHeldByService $port 'RpcEptMapper'); " +
            "'rpc=' + (Test-AuditusPortHeldByService 135 'RpcEptMapper')",
            string.Empty);

        output.ShouldBe(["foreign=False", "missing=False", "free=False", "rpc=True"]);
    }

    [Test]
    public void A_32_bit_powershell_is_refused_before_it_acts_on_the_program_folder()
    {
        var wow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64", "WindowsPowerShell", "v1.0", WindowsPowerShell);
        Assume.That(Environment.Is64BitOperatingSystem && File.Exists(wow), "no 32-bit Windows PowerShell on this PC");

        var command = $". '{WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.CommonScript)}'; " +
            "try { Get-AuditusProgramRoot; 'used' } catch { 'refused' }; Get-AuditusDataRoot";
        var output = RunProcess(wow, $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command}\"", new Dictionary<string, string>());

        output.ShouldBe(["refused", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CogiArtAuditus")]);
    }

    [Test]
    public void The_read_grant_reaches_the_existing_code_file_a_renewed_one_and_is_found_again_on_a_re_run()
    {
        const string reader = "S-1-5-21-1004336348-1177238915-682003330-1001";
        File.WriteAllText(Path.Combine(_folder, "setup-code.txt"), "ABCD-EFGH-JKMN-PQRS");

        var output = RunCommon(
            "$f = $env:AUDITUS_TEST_VALUE; $s = $env:AUDITUS_TEST_SECOND_VALUE; Add-AuditusReadAccess $f $s; " +
            "$file = Join-Path $f 'setup-code.txt'; $tmp = $file + '.tmp'; " +
            "function Get-Inherited([string]$p) { @((Get-Acl -LiteralPath $p).GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]) | " +
            "Where-Object { $_.IdentityReference.Value -eq $s -and $_.IsInherited }).Count }; " +
            "'existing=' + (Get-Inherited $file); " +
            "[System.IO.File]::WriteAllText($tmp, 'WXYZ-WXYZ-WXYZ-WXYZ'); [System.IO.File]::Delete($file); [System.IO.File]::Move($tmp, $file); " +
            "'renewed=' + (Get-Inherited $file); " +
            "'found=' + (@(Get-AuditusGrantedUserSids $f @()) -join ',')",
            _folder, reader);

        output.ShouldBe(["existing=1", "renewed=1", "found=" + reader]);
    }

    [Test]
    public void The_read_grant_refuses_anything_but_a_user_sid_and_changes_nothing()
    {
        var output = RunCommon(
            "$f = $env:AUDITUS_TEST_VALUE; $before = (Get-Acl -LiteralPath $f).Sddl; " +
            "try { Add-AuditusReadAccess $f 'S-1-1-0'; 'added' } catch { 'refused' }; " +
            "'same=' + ((Get-Acl -LiteralPath $f).Sddl -eq $before)",
            _folder);

        output.ShouldBe(["refused", "same=True"]);
    }

    [TestCase("True", "ABCD-EFGH-JKMN-PQRS", "http://127.0.0.1:5080/setup#code=ABCD-EFGH-JKMN-PQRS")]
    [TestCase("True", "abcd-efgh-jkmn-pqrs", "http://127.0.0.1:5080/setup")]
    [TestCase("True", "ABCD-EFGH-JKMN-PQRS&x=1", "http://127.0.0.1:5080/setup")]
    [TestCase("True", "", "http://127.0.0.1:5080/setup")]
    [TestCase("False", "ABCD-EFGH-JKMN-PQRS", "http://127.0.0.1:5080/")]
    public void The_launcher_puts_only_a_well_formed_code_into_the_setup_link(string setupOpen, string code, string expected)
    {
        RunCommon(
                "Get-AuditusLaunchUrl ($env:AUDITUS_TEST_VALUE -eq 'True') $env:AUDITUS_TEST_SECOND_VALUE", setupOpen, code)
            .Single().ShouldBe(expected);
    }

    [TestCase("S-1-1-0")]
    [TestCase("S-1-5-32-544")]
    public void The_launcher_refuses_a_grant_for_a_group_and_opens_nothing(string sid)
    {
        var (exitCode, output, error) = RunLauncherGrant(sid);

        exitCode.ShouldBe(1);
        output.ShouldBeEmpty();
        error.ShouldContain(GrantNeedsUserAccount);
    }

    [Test]
    public void The_launcher_refuses_a_grant_for_a_user_without_administrator_rights()
    {
        var principal = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent());
        Assume.That(!principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator), "the test runs elevated, it would change the real setup folder");

        var (exitCode, output, error) = RunLauncherGrant(System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value);

        exitCode.ShouldBe(1);
        output.ShouldBeEmpty();
        error.ShouldContain(GrantNeedsAdministrator);
    }

    private static (int ExitCode, string Output, string Error) RunLauncherGrant(string sid)
    {
        var launcher = WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.LauncherScript);
        return Run(WindowsPowerShell, $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{launcher}\" -GrantSetupRead {sid}", []);
    }

    [Test]
    public void The_port_check_of_the_setup_names_the_program_that_holds_the_api_port_and_says_so_in_its_exit_code()
    {
        var resultPath = Path.Combine(_folder, "ports.txt");
        var listener = new TcpListener(IPAddress.Loopback, AuditusHttpPort);
        try
        {
            listener.Start();
        }
        catch (SocketException)
        {
            Assert.Ignore($"Port {AuditusHttpPort} is already in use on this machine.");
        }

        try
        {
            var (exitCode, _, error) = RunSetupCheck(SetupPortCheckScript, $"-ResultPath \"{resultPath}\"");

            exitCode.ShouldBe(CheckFound, error);
            using var self = Process.GetCurrentProcess();
            File.ReadAllLines(resultPath).ShouldContain($"in-use|{AuditusHttpPort}|{self.Id}|{self.ProcessName}");
        }
        finally
        {
            listener.Stop();
        }
    }

    [Test]
    public void The_runtime_check_of_the_setup_measures_against_the_release_minimums_and_lists_what_is_missing()
    {
        var present = WriteRelease("present", $"{Environment.Version.Major}.0.0");
        var future = WriteRelease("future", FutureRuntimeVersion);
        var presentResult = Path.Combine(_folder, "present.txt");
        var futureResult = Path.Combine(_folder, "future.txt");
        var brokenResult = Path.Combine(_folder, "broken.txt");

        var (presentCode, _, presentError) = RunSetupCheck(SetupRuntimeCheckScript, $"-ReleasePath \"{present}\" -ResultPath \"{presentResult}\"");
        var (futureCode, _, futureError) = RunSetupCheck(SetupRuntimeCheckScript, $"-ReleasePath \"{future}\" -ResultPath \"{futureResult}\"");
        var (brokenCode, _, _) = RunSetupCheck(SetupRuntimeCheckScript, $"-ReleasePath \"{Path.Combine(_folder, "none")}\" -ResultPath \"{brokenResult}\"");

        presentCode.ShouldBe(CheckPassed, presentError);
        File.ReadAllLines(presentResult).Length.ShouldBe(1);
        Directory.Exists(File.ReadAllLines(presentResult)[0]).ShouldBeTrue();
        futureCode.ShouldBe(CheckFound, futureError);
        File.ReadAllLines(futureResult).Skip(1).ShouldBe(
            [$"Microsoft.NETCore.App|{FutureRuntimeVersion}", $"Microsoft.AspNetCore.App|{FutureRuntimeVersion}"]);
        brokenCode.ShouldBe(CheckFailed);
        File.ReadAllText(brokenResult).ShouldNotBeEmpty();
    }

    private string WriteRelease(string name, string runtimeVersion)
    {
        var rid = RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "win-arm64" : "win-x64";
        var path = Path.Combine(_folder, name + "-RELEASE");
        File.WriteAllText(path, $"version 1.0.0\nrid {rid}\nruntime Microsoft.NETCore.App {runtimeVersion}\nruntime Microsoft.AspNetCore.App {runtimeVersion}\n");
        return path;
    }

    private static (int ExitCode, string Output, string Error) RunSetupCheck(string script, string arguments) =>
        Run(WindowsPowerShell, $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{WindowsInstallScriptsGuardTests.ScriptPath(script)}\" {arguments}", []);

    [TestCase("10.0.3", "10.0.2", "0")]
    [TestCase("10.0.3", "10.0.3", "0")]
    [TestCase("10.0.3", "10.0.4", "1")]
    [TestCase("11.0.0", "10.0.0", "1")]
    [TestCase("10.0.0-rc.2.25502.107", "10.0.0", "0")]
    public void The_runtime_detection_wants_the_same_major_version_at_or_above_the_minimum(string installed, string minimum, string missing)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "shared", "Microsoft.NETCore.App", installed));

        RunCommon(
            "(Get-AuditusMissingRuntimes $env:AUDITUS_TEST_VALUE @{ 'Microsoft.NETCore.App' = $env:AUDITUS_TEST_SECOND_VALUE }).Count",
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
        var (exitCode, output, error) = Run(fileName, arguments, environment);
        exitCode.ShouldBe(0, error);
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>A start of a program with redirected output, without the module path of a PowerShell 7 parent.</summary>
    private static ProcessStartInfo CreateStartInfo(string fileName, string arguments, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(fileName, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment.Remove(InheritedModulePathVariable);
        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        return start;
    }

    private static (int ExitCode, string Output, string Error) Run(string fileName, string arguments, Dictionary<string, string> environment)
    {
        using var process = Process.Start(CreateStartInfo(fileName, arguments, environment))!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeoutMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{fileName} did not end within {TimeoutMilliseconds} ms and was ended.");
        }

        Task.WaitAll(output, error);
        return (process.ExitCode, output.Result, error.Result);
    }
}
