// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The Inno Setup script of the Windows setup (installer package P4, deploy/windows/installer/Auditus.iss) and its package build as
/// text: the AppId is frozen (changing it would make Windows see a second product next to installed copies); the setup needs
/// administrator rights, installs in 64-bit mode and runs the 64-bit Windows PowerShell; the x64 setup refuses ARM64 Windows and the
/// arm64 setup everything else; Auditus is opened only through the launcher as the original user (the Finish entry with
/// <c>runasoriginaluser</c> and <c>postinstall</c>, the Start menu entry, never elevated) and never by a silent setup; the store flavour
/// carries the Microsoft runtime installers; every message exists in German, English, French and Italian; the setup refuses another
/// setup folder and checks the ports before the runtime, both through scripts of the package; the names the setup shares with
/// AuditusInstallCommon.ps1 (folders, markers, exit codes of the checks, framework names) and with the CI scripts (AppId, setup
/// folder, reports) are equal; the uninstaller keeps the data unless asked; the runtime pin checks Microsoft's SHA-512 and signature;
/// the pin values and the Inno Setup version are checked before a build; the CI gate never signs and the setup signs only when a sign
/// tool is passed; every elevated entry script starts with the machine's module path; the icon carries the sizes Windows shows.
/// Behaviour of the check scripts is tested under Windows PowerShell 5.1 in <see cref="WindowsInstallScriptsWindowsTests"/>.
/// </summary>
[TestFixture]
public partial class WindowsSetupGuardTests
{
    private const string SetupScript = "installer/Auditus.iss";
    private const string IconFile = "installer/auditus.ico";
    private const string PackageScript = "New-AuditusPackage.ps1";
    private const string RuntimePinScript = "Get-AuditusRuntimePin.ps1";
    private const string PortCheckScript = "Test-AuditusSetupPorts.ps1";
    private const string RuntimeCheckScript = "Test-AuditusSetupRuntime.ps1";
    private const string SetupCiScript = "ci/AuditusSetupCi.ps1";
    private const string BundleWorkflow = ".github/workflows/auditus-windows-bundle.yml";
    private const string FrozenAppId = "78535666-E706-45C4-95E1-36C9A86BB505";
    private const string KlacksAppId = "6F1B7D52-3C0E-4B8A-9E41-5A2D8C7F0B13";
    private const string LauncherCommand = "{sys}\\conhost.exe";
    private const string LauncherParametersUse = "{#LauncherParameters}";
    private const string ModulePathAssignment = "$env:PSModulePath = [Environment]::";
    private const string ModulePathOfTheMachine = "('PSModulePath', 'Machine')";
    private const int IconHeaderBytes = 6;
    private const int IconEntryBytes = 16;
    private const int IconCountOffset = 4;
    private const int LargestIconSize = 256;

    private static readonly string[] Languages = ["english", "german", "french", "italian"];
    private static readonly int[] IconSizes = [16, 32, 48, LargestIconSize];
    private static readonly string[] SigningMarks = ["certum", "signtool", "SignToolCommand", "environment:", "/DSign"];
    private static readonly string[] ElevatedEntryScripts =
    [
        "Install-AuditusPackage.ps1", "Install-Auditus.ps1", "Uninstall-Auditus.ps1", "Reset-AuditusOwner.ps1",
        WindowsInstallScriptsGuardTests.LauncherScript, PortCheckScript, RuntimeCheckScript,
    ];

    /// <summary>Define of Auditus.iss -> variable of AuditusInstallCommon.ps1 with the same value.</summary>
    private static readonly Dictionary<string, string> SharedDefines = new()
    {
        ["ScriptsFolder"] = "AuditusScriptsFolderName",
        ["BundleFolder"] = "AuditusPackageBundleFolderName",
        ["ReleaseFile"] = "AuditusReleaseFileName",
        ["CurrentLink"] = "AuditusCurrentLinkName",
        ["LauncherScript"] = "AuditusLauncherScriptName",
        ["ReadyMarker"] = "AuditusReadyMarker",
        ["CompletedMarker"] = "AuditusCompletedMarker",
        ["FailedMarker"] = "AuditusFailedMarker",
    };

    /// <summary>Pascal constant of Auditus.iss -> variable of AuditusInstallCommon.ps1 with the same value.</summary>
    private static readonly Dictionary<string, string> SharedConstants = new()
    {
        ["CheckPassed"] = "AuditusCheckPassed",
        ["CheckFound"] = "AuditusCheckFound",
        ["CheckFailedCode"] = "AuditusCheckFailed",
        ["CheckReservedPort"] = "AuditusCheckReservedPort",
        ["AspNetCoreFramework"] = "AuditusAspNetCoreFramework",
        ["NetCoreFramework"] = "AuditusNetCoreFramework",
        ["FieldSeparator"] = "AuditusCheckFieldSeparator",
    };

    private static string Setup() => File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(SetupScript)).Replace("\r\n", "\n");

    private static string Script(string name) => File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(name)).Replace("\r\n", "\n");

    private static string Define(string name)
    {
        var match = Regex.Match(Setup(), $"^#define {name} \"(?<value>[^\"]*)\"$", RegexOptions.Multiline);
        match.Success.ShouldBeTrue(name);
        return match.Groups["value"].Value;
    }

    private static string[] Section(string name)
    {
        var lines = Setup().Split('\n');
        var start = Array.IndexOf(lines, $"[{name}]");
        start.ShouldBeGreaterThanOrEqualTo(0, name);
        return lines.Skip(start + 1).TakeWhile(line => !line.StartsWith('[')).Where(line => line.Length > 0).ToArray();
    }

    [Test]
    public void The_app_id_is_frozen_and_not_the_one_of_klacks()
    {
        var appId = AppIdLine().Match(Setup());

        appId.Success.ShouldBeTrue();
        appId.Groups["id"].Value.ShouldBe(FrozenAppId);
        appId.Groups["id"].Value.ShouldNotBe(KlacksAppId);
        Script(SetupCiScript).ShouldContain($"$AuditusCiAppId = '{{{FrozenAppId}}}'", Case.Sensitive);
    }

    [Test]
    public void The_setup_folder_reports_and_uninstaller_of_the_ci_scripts_are_the_ones_of_the_setup()
    {
        var ci = Script(SetupCiScript);
        var folder = Define("SetupFolder");

        Setup().ShouldContain("\nDefaultDirName={#SetupFolder}\n", Case.Sensitive);
        folder.ShouldStartWith("{commonpf64}\\");
        ci.ShouldContain($"$AuditusCiSetupFolderName = '{folder["{commonpf64}\\".Length..]}'", Case.Sensitive);
        ci.ShouldContain($"$AuditusCiReportsFolderName = '{Define("ReportsFolder")}'", Case.Sensitive);
        ci.ShouldContain($"$AuditusCiInstallReportFilter = '{Define("InstallReportPrefix")}*.txt'", Case.Sensitive);
        ci.ShouldContain($"$AuditusCiUninstallReportFilter = '{Define("UninstallReportPrefix")}*.txt'", Case.Sensitive);
        Define("ProgramRoot").ShouldBe("{commonpf64}\\" + WindowsInstallScriptsGuardTests.CommonValues()["AuditusFolderName"]);
    }

    [Test]
    public void The_names_the_setup_shares_with_the_install_scripts_are_equal()
    {
        var common = WindowsInstallScriptsGuardTests.CommonValues();
        var setup = Setup();

        foreach (var (define, variable) in SharedDefines)
        {
            Define(define).ShouldBe(common[variable], define);
        }

        foreach (var (constant, variable) in SharedConstants)
        {
            var match = Regex.Match(setup, $@"^  {constant} = '?(?<value>[^';]*)'?;$", RegexOptions.Multiline);
            match.Success.ShouldBeTrue(constant);
            match.Groups["value"].Value.ShouldBe(common[variable], constant);
        }

        common["AuditusRequiredFrameworks"].ShouldBe("@($AuditusNetCoreFramework, $AuditusAspNetCoreFramework)");
        foreach (var script in new[] { PortCheckScript, RuntimeCheckScript })
        {
            Script(script).ShouldContain($"$LoadFailedExitCode = {common["AuditusCheckFailed"]}\n", Case.Sensitive, script);
        }
    }

    [Test]
    public void The_setup_needs_administrator_rights_installs_in_64_bit_mode_and_runs_the_64_bit_powershell()
    {
        var setup = Setup();

        setup.ShouldContain("\nPrivilegesRequired=admin\n", Case.Sensitive);
        setup.ShouldContain("\nArchitecturesAllowed={#ArchAllowed}\n", Case.Sensitive);
        setup.ShouldContain("\nArchitecturesInstallIn64BitMode={#ArchAllowed}\n", Case.Sensitive);
        Define("PowerShellExe").ShouldBe("{sys}\\WindowsPowerShell\\v1.0\\powershell.exe");
        setup.ShouldNotContain("{sysnative}");
        setup.ShouldNotContain("{syswow64}");
    }

    [Test]
    public void The_x64_setup_refuses_arm64_windows_and_the_arm64_setup_everything_else()
    {
        var setup = Setup();

        setup.ShouldContain("#if Arch == \"x64\"\n  #define ArchAllowed \"x64os\"\n#elif Arch == \"arm64\"\n  #define ArchAllowed \"arm64\"\n#else", Case.Sensitive);
        setup.ShouldNotContain("x64compatible");
    }

    [Test]
    public void Auditus_is_opened_only_through_the_launcher_as_the_original_user_and_never_by_a_silent_setup()
    {
        var run = Section("Run");
        var icons = Section("Icons");
        var common = WindowsInstallScriptsGuardTests.CommonValues();

        run.Length.ShouldBe(1);
        icons.Length.ShouldBe(1);
        var flags = Parameter(run[0], "Flags").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        flags.ShouldContain("postinstall");
        flags.ShouldContain("runasoriginaluser");
        flags.ShouldContain("skipifsilent");
        flags.ShouldNotContain("runascurrentuser");
        Parameter(run[0], "Filename").ShouldBe(LauncherCommand);
        Parameter(run[0], "Parameters").ShouldBe(LauncherParametersUse);
        Parameter(run[0], "Check").ShouldBe("InstallSucceeded");
        Parameter(icons[0], "Name").ShouldBe("{autoprograms}\\Auditus");
        Parameter(icons[0], "Filename").ShouldBe(LauncherCommand);
        Parameter(icons[0], "Parameters").ShouldBe(LauncherParametersUse);
        icons[0].ShouldNotContain("runas", Case.Insensitive);
        Setup().ShouldNotContain("AsOriginalUser(", Case.Sensitive);
        Setup().ShouldContain(
            "#define LauncherParameters '--headless \"\"' + PowerShellExe + '\"\" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"\"' + ProgramRoot + '\\' + ScriptsFolder + '\\' + LauncherScript + '\"\"'",
            Case.Sensitive);
        common["AuditusLauncherScriptName"].ShouldBe(Define("LauncherScript"));
    }

    [Test]
    public void The_store_flavour_carries_the_runtime_installers()
    {
        var files = Section("Files");

        files.ShouldContain("Source: \"{#RuntimeDir}\\{#AspNetCoreFile}\"; Flags: dontcopy noencryption");
        files.ShouldContain("Source: \"{#RuntimeDir}\\{#NetCoreFile}\"; Flags: dontcopy noencryption");
    }

    [Test]
    public void Every_message_exists_in_german_english_french_and_italian()
    {
        var languages = Section("Languages").Select(line => Parameter(line, "Name")).ToList();
        var keys = Section("CustomMessages")
            .Select(line => MessageKey().Match(line))
            .Where(match => match.Success)
            .GroupBy(match => match.Groups["language"].Value)
            .ToDictionary(group => group.Key, group => group.Select(match => match.Groups["key"].Value).Order(StringComparer.Ordinal).ToList());

        languages.ShouldBe(Languages);
        keys.Keys.Order(StringComparer.Ordinal).ShouldBe(Languages.Order(StringComparer.Ordinal));
        foreach (var language in Languages)
        {
            keys[language].ShouldBe(keys["english"], language);
        }

        foreach (var key in CustomMessageUse().Matches(Setup()).Select(match => match.Groups["key"].Value).Distinct())
        {
            keys["english"].ShouldContain(key);
        }
    }

    [Test]
    public void Before_any_change_the_setup_checks_its_folder_then_the_ports_then_the_runtime_through_scripts_of_the_package()
    {
        var setup = Setup();
        var prepare = setup[setup.IndexOf("function PrepareToInstall", StringComparison.Ordinal)..];
        var package = Script(PackageScript);

        prepare.IndexOf("ExpandConstant('{#SetupFolder}')", StringComparison.Ordinal)
            .ShouldBeLessThan(prepare.IndexOf("CheckPorts", StringComparison.Ordinal));
        prepare.IndexOf("CheckPorts", StringComparison.Ordinal).ShouldBeLessThan(prepare.IndexOf("EnsureRuntime", StringComparison.Ordinal));
        Define("PortCheckScript").ShouldBe(PortCheckScript);
        Define("RuntimeCheckScript").ShouldBe(RuntimeCheckScript);
        setup.ShouldNotContain("-RuntimeMinimum", Case.Sensitive);
        foreach (var source in FileSource().Matches(setup).Select(match => match.Groups["script"].Value))
        {
            var script = source.StartsWith("{#", StringComparison.Ordinal) ? Define(source[2..^1]) : source;
            package.ShouldContain($"'{script}'", Case.Sensitive, script);
            File.Exists(WindowsInstallScriptsGuardTests.ScriptPath(script)).ShouldBeTrue(script);
        }
    }

    [Test]
    public void No_field_is_read_into_the_variable_it_is_read_from()
    {
        SelfAssignedField().Matches(Setup()).Select(match => match.Value).ShouldBeEmpty();
    }

    [Test]
    public void The_uninstaller_asks_with_no_as_the_default_answer()
    {
        Setup().ShouldContain("MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES", Case.Sensitive);
    }

    [Test]
    public void The_runtime_pin_checks_the_sha_512_and_the_signature_of_microsoft()
    {
        var script = Script(RuntimePinScript);

        script.ShouldContain("$DownloadHost = 'https://builds.dotnet.microsoft.com/'", Case.Sensitive);
        script.ShouldContain("Get-FileHash -Algorithm SHA512", Case.Sensitive);
        script.ShouldContain("if ($actual -ne $sha512)", Case.Sensitive);
        script.ShouldContain("if ($signature.Status -ne 'Valid')", Case.Sensitive);
        script.ShouldContain("if ($fields -notcontains ($OrganisationPrefix + $AuditusMicrosoftPublisher))", Case.Sensitive);
        script.IndexOf("Assert-MicrosoftRuntimeInstaller $path", StringComparison.Ordinal)
            .ShouldBeLessThan(script.IndexOf("Get-FileHash -Algorithm SHA256", StringComparison.Ordinal));
    }

    [Test]
    public void The_pin_values_and_the_inno_setup_version_are_checked_before_a_build()
    {
        var setup = Setup();
        var package = Script(PackageScript);

        setup.ShouldStartWith("; Copyright", Case.Sensitive);
        setup.ShouldContain("#if Ver < EncodeVer(6, 4, 0)\n  #error", Case.Sensitive);
        foreach (var value in new[] { "AspNetCoreSha256", "NetCoreSha256" })
        {
            setup.ShouldContain($"#if CheckBad || Len({value}) != Sha256Length\n  #error", Case.Sensitive, value);
        }

        foreach (var value in new[] { "RuntimeVersion", "AspNetCoreFile", "NetCoreFile", "AspNetCoreUrl", "NetCoreUrl" })
        {
            setup.ShouldContain($"#expr CheckValue = {value}, CheckAllowed = ", Case.Sensitive, value);
        }

        setup.ShouldContain("(Length('{#AspNetCoreSha256}') <> Sha256Length) or (Length('{#NetCoreSha256}') <> Sha256Length)", Case.Sensitive);
        setup.ShouldContain("#ifndef SetupBaseName\n  #error", Case.Sensitive);
        package.ShouldContain("$PinSha256Pattern = '^[0-9a-f]{64}$'", Case.Sensitive);
        package.ShouldContain("$PinVersionPattern = '^\\d+\\.\\d+\\.\\d+$'", Case.Sensitive);
        package.ShouldContain("$PinFileNamePattern = '^[A-Za-z0-9._-]+$'", Case.Sensitive);
        package.ShouldContain("$MinimumInnoSetupVersion = [Version]'6.4'", Case.Sensitive);
        package.ShouldContain("Assert-InnoSetupVersion $iscc", Case.Sensitive);
        package.ShouldContain("\"/DSetupBaseName=$setupBaseName\"", Case.Sensitive);
    }

    [Test]
    public void The_gate_never_signs_and_the_setup_signs_only_with_a_sign_tool()
    {
        var workflow = string.Join('\n', File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, BundleWorkflow))
            .Replace("\r\n", "\n").Split('\n').Where(line => !line.TrimStart().StartsWith('#')));
        var package = Script(PackageScript);

        SigningMarks.Where(mark => workflow.Contains(mark, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
        Setup().ShouldContain("#ifdef Sign\nSignTool=signtool\nSignedUninstaller=yes\n#endif", Case.Sensitive);
        Regex.Count(Setup(), "SignTool=").ShouldBe(1);
        package.ShouldContain("if ($SignToolCommand) { $isccArguments += @('/DSign', \"/Ssigntool=$SignToolCommand\") }", Case.Sensitive);
        Regex.Count(package, "/DSign").ShouldBe(1);
    }

    [Test]
    public void Every_elevated_entry_script_first_takes_the_module_path_of_the_machine()
    {
        foreach (var name in ElevatedEntryScripts)
        {
            var statement = FirstStatementAfterParameters(Script(name));
            statement.ShouldStartWith(ModulePathAssignment, Case.Sensitive, name);
            statement.ShouldEndWith(ModulePathOfTheMachine, Case.Sensitive, name);
        }
    }

    [Test]
    public void The_icon_carries_the_sizes_windows_shows()
    {
        var icon = File.ReadAllBytes(WindowsInstallScriptsGuardTests.ScriptPath(IconFile));
        var count = BitConverter.ToUInt16(icon, IconCountOffset);
        var sizes = Enumerable.Range(0, count)
            .Select(index => icon[IconHeaderBytes + index * IconEntryBytes])
            .Select(width => width == 0 ? LargestIconSize : width)
            .ToList();

        IconSizes.ShouldAllBe(size => sizes.Contains(size));
        Define("IconFileName").ShouldBe("auditus.ico");
    }

    private static string Parameter(string entry, string name)
    {
        var match = Regex.Match(entry, $@"(?:^|;\s*){name}:\s*(?:""(?<quoted>(?:[^""]|"""")*)""|(?<plain>[^;]*))");
        match.Success.ShouldBeTrue($"{name} in {entry}");
        return match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value.Trim();
    }

    /// <summary>The first line after the closing parenthesis of the script's param block that is neither empty nor a comment.</summary>
    private static string FirstStatementAfterParameters(string script)
    {
        var start = script.IndexOf("\nparam(", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);
        var depth = 0;
        var index = start + 1;
        for (; index < script.Length; index++)
        {
            if (script[index] == '(')
            {
                depth++;
            }
            else if (script[index] == ')' && --depth == 0)
            {
                break;
            }
        }

        return script[(index + 1)..].Split('\n').Select(line => line.Trim())
            .First(line => line.Length > 0 && !line.StartsWith('#'));
    }

    [GeneratedRegex(@"^AppId=\{\{(?<id>[0-9A-F-]{36})\}$", RegexOptions.Multiline)]
    private static partial Regex AppIdLine();

    [GeneratedRegex(@"^(?<language>[a-z]+)\.(?<key>[A-Za-z]+)=")]
    private static partial Regex MessageKey();

    [GeneratedRegex(@"(?:CustomMessage\('|\{cm:)(?<key>[A-Za-z]+)")]
    private static partial Regex CustomMessageUse();

    [GeneratedRegex(@"Source: ""\{#SourceDir\}\\\{#ScriptsFolder\}\\(?<script>[A-Za-z{}#-]+(?:\.ps1)?)""")]
    private static partial Regex FileSource();

    /// <summary>Pascal Script keeps the rest, not the result, in <c>X := NextField(X, ...)</c> (seen in the CI gate on 2026-12-16).</summary>
    [GeneratedRegex(@"\b(?<target>[A-Za-z]+) := NextField\(\k<target>\b")]
    private static partial Regex SelfAssignedField();
}
