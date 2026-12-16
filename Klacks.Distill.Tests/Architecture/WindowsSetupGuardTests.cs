// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Inno Setup script of the Windows setup (installer package P4, deploy/windows/installer/Distill.iss) and its package build as
/// text: the AppId is frozen (changing it would make Windows see a second product next to installed copies); the setup needs
/// administrator rights, installs in 64-bit mode and runs the 64-bit Windows PowerShell; the x64 setup refuses ARM64 Windows and the
/// arm64 setup everything else; Distill is opened only through the launcher as the original user (the Finish entry with
/// <c>runasoriginaluser</c> and <c>postinstall</c>, the Start menu entry, never elevated) and never by a silent setup; the store flavour
/// carries the Microsoft runtime installers and never downloads; every message exists in German, English, French and Italian; the
/// setup checks the ports before the runtime and installs with the runtime pin; the uninstaller keeps the data unless asked; the
/// runtime detection reads the same place as the install script; the runtime pin checks Microsoft's SHA-512 and signature; the CI gate
/// never signs and the setup signs only when a sign tool is passed; the icon carries the sizes Windows shows.
/// </summary>
[TestFixture]
public partial class WindowsSetupGuardTests
{
    private const string SetupScript = "installer/Distill.iss";
    private const string IconFile = "installer/distill.ico";
    private const string PackageScript = "New-DistillPackage.ps1";
    private const string RuntimePinScript = "Get-DistillRuntimePin.ps1";
    private const string PortCheckScript = "Test-DistillSetupPorts.ps1";
    private const string BundleWorkflow = ".github/workflows/distill-windows-bundle.yml";
    private const string FrozenAppId = "78535666-E706-45C4-95E1-36C9A86BB505";
    private const string KlacksAppId = "6F1B7D52-3C0E-4B8A-9E41-5A2D8C7F0B13";
    private const string LauncherCommand = "{sys}\\conhost.exe";
    private const string LauncherParameters =
        "--headless \"\"{sys}\\WindowsPowerShell\\v1.0\\powershell.exe\"\" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"\"{commonpf64}\\KlacksDistill\\scripts\\Open-Distill.ps1\"\"";
    private const int IconHeaderBytes = 6;
    private const int IconEntryBytes = 16;
    private const int IconCountOffset = 4;
    private const int LargestIconSize = 256;

    private static readonly string[] Languages = ["english", "german", "french", "italian"];
    private static readonly int[] IconSizes = [16, 32, 48, LargestIconSize];
    private static readonly string[] SigningMarks = ["certum", "signtool", "SignToolCommand", "environment:", "/DSign"];

    private static string Setup() => File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(SetupScript)).Replace("\r\n", "\n");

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
        File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath("ci/DistillSetupCi.ps1"))
            .ShouldContain($"$DistillCiAppId = '{{{FrozenAppId}}}'", Case.Sensitive);
    }

    [Test]
    public void The_setup_needs_administrator_rights_installs_in_64_bit_mode_and_runs_the_64_bit_powershell()
    {
        var setup = Setup();

        setup.ShouldContain("\nPrivilegesRequired=admin\n", Case.Sensitive);
        setup.ShouldContain("\nArchitecturesAllowed={#ArchAllowed}\n", Case.Sensitive);
        setup.ShouldContain("\nArchitecturesInstallIn64BitMode={#ArchAllowed}\n", Case.Sensitive);
        setup.ShouldContain("#define PowerShellExe \"{sys}\\WindowsPowerShell\\v1.0\\powershell.exe\"", Case.Sensitive);
        setup.ShouldNotContain("{sysnative}");
        setup.ShouldNotContain("{syswow64}");
        Regex.Count(setup, @"Exec\(PowerShellExe,").ShouldBe(3);
    }

    [Test]
    public void The_x64_setup_refuses_arm64_windows_and_the_arm64_setup_everything_else()
    {
        var setup = Setup();

        setup.ShouldContain("#if Arch == \"x64\"\n  #define ArchAllowed \"x64os\"\n#elif Arch == \"arm64\"\n  #define ArchAllowed \"arm64\"\n#else", Case.Sensitive);
        setup.ShouldNotContain("x64compatible");
    }

    [Test]
    public void Distill_is_opened_only_through_the_launcher_as_the_original_user_and_never_by_a_silent_setup()
    {
        var run = Section("Run");
        var icons = Section("Icons");
        var launcherRuns = run.Where(line => line.Contains("Open-Distill.ps1", StringComparison.Ordinal)).ToList();

        launcherRuns.Count.ShouldBe(1);
        icons.Length.ShouldBe(1);
        foreach (var entry in run)
        {
            var flags = Parameter(entry, "Flags").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            flags.ShouldContain("postinstall", entry);
            flags.ShouldContain("runasoriginaluser", entry);
            flags.ShouldContain("skipifsilent", entry);
            flags.ShouldNotContain("runascurrentuser", entry);
        }

        Parameter(launcherRuns[0], "Filename").ShouldBe(LauncherCommand);
        Parameter(launcherRuns[0], "Parameters").ShouldBe(LauncherParameters);
        Parameter(launcherRuns[0], "Check").ShouldBe("InstallSucceeded");
        Parameter(icons[0], "Name").ShouldBe("{autoprograms}\\Distill");
        Parameter(icons[0], "Filename").ShouldBe(LauncherCommand);
        Parameter(icons[0], "Parameters").ShouldBe(LauncherParameters);
        icons[0].ShouldNotContain("runas", Case.Insensitive);
        Setup().ShouldNotContain("AsOriginalUser(", Case.Sensitive);
    }

    [Test]
    public void The_launcher_of_the_setup_is_the_installed_copy_of_the_install_scripts()
    {
        var common = File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.CommonScript));

        common.ShouldContain("$DistillFolderName = 'KlacksDistill'", Case.Sensitive);
        common.ShouldContain("$DistillScriptsFolderName = 'scripts'", Case.Sensitive);
        common.ShouldContain($"$DistillLauncherScriptName = '{WindowsInstallScriptsGuardTests.LauncherScript}'", Case.Sensitive);
        Setup().ShouldContain("#define ProgramRoot \"{commonpf64}\\KlacksDistill\"", Case.Sensitive);
    }

    [Test]
    public void The_store_flavour_carries_the_runtime_installers_and_never_downloads()
    {
        var code = Setup()[Setup().IndexOf("\n[Code]\n", StringComparison.Ordinal)..];
        var outsideWeb = LinesOutsideWebFlavour(code.Split('\n'));
        var files = Section("Files");

        outsideWeb.Where(line => line.Contains("Download", StringComparison.Ordinal)).ShouldBeEmpty();
        Setup().ShouldContain("DownloadTemporaryFile('{#AspNetCoreUrl}', '{#AspNetCoreFile}', '{#AspNetCoreSha256}', nil);", Case.Sensitive);
        Setup().ShouldContain("DownloadPage.Add('{#NetCoreUrl}', '{#NetCoreFile}', '{#NetCoreSha256}');", Case.Sensitive);
        files.ShouldContain("Source: \"{#RuntimeDir}\\{#AspNetCoreFile}\"; Flags: dontcopy noencryption");
        files.ShouldContain("Source: \"{#RuntimeDir}\\{#NetCoreFile}\"; Flags: dontcopy noencryption");
        Setup().ShouldContain("#define SetupBaseName \"Distill-Setup-Store-win-\" + Arch", Case.Sensitive);
        Setup().ShouldContain("#define SetupBaseName \"Distill-Setup-win-\" + Arch", Case.Sensitive);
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
    public void The_setup_checks_the_ports_before_the_runtime_and_installs_with_the_runtime_pin()
    {
        var setup = Setup();
        var prepare = setup[setup.IndexOf("function PrepareToInstall", StringComparison.Ordinal)..];
        var package = File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(PackageScript));

        prepare.IndexOf("CheckPorts", StringComparison.Ordinal).ShouldBeLessThan(prepare.IndexOf("EnsureRuntime", StringComparison.Ordinal));
        setup.ShouldContain($"#define PortCheckScript \"{PortCheckScript}\"", Case.Sensitive);
        setup.ShouldContain("' -HealthTimeoutSeconds {#HealthWaitSeconds} -RuntimeMinimum {#RuntimeVersion}'", Case.Sensitive);
        setup.ShouldContain("\\package\\scripts\\Install-DistillPackage.ps1", Case.Sensitive);
        setup.ShouldContain("' -Unattended -ReportPath \"'", Case.Sensitive);
        package.ShouldContain($"'{PortCheckScript}'", Case.Sensitive);
        File.Exists(WindowsInstallScriptsGuardTests.ScriptPath(PortCheckScript)).ShouldBeTrue();
        foreach (var source in FileSource().Matches(setup).Select(match => match.Groups["script"].Value))
        {
            package.ShouldContain($"'{source}'", Case.Sensitive, source);
        }
    }

    [Test]
    public void The_runtime_detection_of_the_setup_reads_the_same_place_as_the_install_script()
    {
        var setup = Setup();
        var common = File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(WindowsInstallScriptsGuardTests.CommonScript));

        common.ShouldContain("\"HKLM:\\SOFTWARE\\dotnet\\Setup\\InstalledVersions\\$architecture\" -Name 'InstallLocation'", Case.Sensitive);
        setup.ShouldContain("RegQueryStringValue(HKLM, 'SOFTWARE\\dotnet\\Setup\\InstalledVersions\\{#Arch}', 'InstallLocation', Location)", Case.Sensitive);
        common.ShouldContain("$DistillRequiredFrameworks = @('Microsoft.NETCore.App', 'Microsoft.AspNetCore.App')", Case.Sensitive);
        setup.ShouldContain("AspNetCoreFramework = 'Microsoft.AspNetCore.App';", Case.Sensitive);
        setup.ShouldContain("NetCoreFramework = 'Microsoft.NETCore.App';", Case.Sensitive);
        setup.ShouldContain("(Installed[0] = Pin[0]) and (CompareRuntimeVersions(Installed, Pin) >= 0)", Case.Sensitive);
    }

    [Test]
    public void No_field_is_read_into_the_variable_it_is_read_from()
    {
        SelfAssignedField().Matches(Setup()).Select(match => match.Value).ShouldBeEmpty();
    }

    [Test]
    public void The_uninstaller_keeps_the_data_unless_the_user_agrees_or_removedata_is_given()
    {
        var setup = Setup();

        setup.ShouldContain("Result := ParamPresent('REMOVEDATA');", Case.Sensitive);
        setup.ShouldContain("if (not Result) and (not UninstallSilent) then", Case.Sensitive);
        setup.ShouldContain("MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES", Case.Sensitive);
        setup.ShouldContain("Arguments := Arguments + ' -RemoveData';", Case.Sensitive);
    }

    [Test]
    public void The_runtime_pin_checks_the_sha_512_and_the_signature_of_microsoft()
    {
        var script = File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(RuntimePinScript));

        script.ShouldContain("$DownloadHost = 'https://builds.dotnet.microsoft.com/'", Case.Sensitive);
        script.ShouldContain("Get-FileHash -Algorithm SHA512", Case.Sensitive);
        script.ShouldContain("if ($actual -ne $sha512)", Case.Sensitive);
        script.ShouldContain("if ($signature.Status -ne 'Valid')", Case.Sensitive);
        script.ShouldContain("if ($fields -notcontains ($OrganisationPrefix + $DistillMicrosoftPublisher))", Case.Sensitive);
        script.IndexOf("Assert-MicrosoftRuntimeInstaller $path", StringComparison.Ordinal)
            .ShouldBeLessThan(script.IndexOf("Get-FileHash -Algorithm SHA256", StringComparison.Ordinal));
    }

    [Test]
    public void The_gate_never_signs_and_the_setup_signs_only_with_a_sign_tool()
    {
        var workflow = string.Join('\n', File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, BundleWorkflow))
            .Replace("\r\n", "\n").Split('\n').Where(line => !line.TrimStart().StartsWith('#')));
        var package = File.ReadAllText(WindowsInstallScriptsGuardTests.ScriptPath(PackageScript));

        SigningMarks.Where(mark => workflow.Contains(mark, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
        Setup().ShouldContain("#ifdef Sign\nSignTool=signtool\nSignedUninstaller=yes\n#endif", Case.Sensitive);
        Regex.Count(Setup(), "SignTool=").ShouldBe(1);
        package.ShouldContain("if ($SignToolCommand) { $isccArguments += @('/DSign', \"/Ssigntool=$SignToolCommand\") }", Case.Sensitive);
        Regex.Count(package, "/DSign").ShouldBe(1);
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
        Setup().ShouldContain("#define IconFileName \"distill.ico\"", Case.Sensitive);
    }

    private static string Parameter(string entry, string name)
    {
        var match = Regex.Match(entry, $@"(?:^|;\s*){name}:\s*(?:""(?<quoted>(?:[^""]|"""")*)""|(?<plain>[^;]*))");
        match.Success.ShouldBeTrue($"{name} in {entry}");
        return match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value.Trim();
    }

    /// <summary>The lines outside every <c>#if Flavour == "web"</c> branch (its <c>#else</c> branch counts as outside).</summary>
    private static List<string> LinesOutsideWebFlavour(IEnumerable<string> lines)
    {
        var outside = new List<string>();
        var inWeb = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed == "#if Flavour == \"web\"")
            {
                inWeb = true;
                continue;
            }

            if (inWeb && (trimmed.StartsWith("#else", StringComparison.Ordinal) || trimmed.StartsWith("#elif", StringComparison.Ordinal) || trimmed == "#endif"))
            {
                inWeb = false;
                continue;
            }

            if (!inWeb)
            {
                outside.Add(line);
            }
        }

        return outside;
    }

    /// <summary>Pascal Script keeps the rest, not the result, in <c>X := NextField(X, ...)</c> (seen in the CI gate on 2026-12-16).</summary>
    [GeneratedRegex(@"\b(?<target>[A-Za-z]+) := NextField\(\k<target>\b")]
    private static partial Regex SelfAssignedField();

    [GeneratedRegex(@"^AppId=\{\{(?<id>[0-9A-F-]{36})\}$", RegexOptions.Multiline)]
    private static partial Regex AppIdLine();

    [GeneratedRegex(@"^(?<language>[a-z]+)\.(?<key>[A-Za-z]+)=")]
    private static partial Regex MessageKey();

    [GeneratedRegex(@"(?:CustomMessage\('|\{cm:)(?<key>[A-Za-z]+)")]
    private static partial Regex CustomMessageUse();

    [GeneratedRegex(@"Source: ""\{#SourceDir\}\\scripts\\(?<script>[A-Za-z-]+\.ps1)""")]
    private static partial Regex FileSource();
}
