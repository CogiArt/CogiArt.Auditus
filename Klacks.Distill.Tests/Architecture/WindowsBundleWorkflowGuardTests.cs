// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The supply chain of the Windows bundle (installer package P2): every action of every workflow of this repository is pinned to a full
/// commit SHA; the bundle workflow starts only by hand, reads the repository and nothing more, uses no secret, builds both Windows
/// runtime identifiers on native runners and runs the .NET tests; the bundle script builds neither the WhatsApp nor the Signal helper;
/// the install job (P3) installs the built bundle of each target under Windows PowerShell 5.1, checks /health and uninstalls it; the
/// installer jobs (P4) build the web and the store setup of both targets and run each one silently, on x64 also with the .NET runtime hidden.
/// Comment lines (<c>#</c>) of the workflow and the script are ignored, so a sentence about a step never stands in for the step.
/// </summary>
[TestFixture]
public partial class WindowsBundleWorkflowGuardTests
{
    private const string WorkflowFolder = ".github/workflows";
    private const string BundleWorkflow = "distill-windows-bundle.yml";
    private const string BundleScript = "deploy/windows/build-windows-bundle.ps1";

    private static readonly string[] WorkflowPatterns = ["*.yml", "*.yaml"];
    private static readonly string[] HelperBuildMarks = ["Klacks.Distill.Helpers", "distill-wa", "distill-sm", "go build"];

    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Workflow() => File.ReadAllText(Path.Combine(RepositoryRoot(), WorkflowFolder, BundleWorkflow));

    private static string WithoutCommentLines(string text) =>
        string.Join('\n', text.Replace("\r\n", "\n").Split('\n').Where(line => !CommentLine().IsMatch(line)));

    [Test]
    public void Every_action_of_every_workflow_is_pinned_to_a_commit()
    {
        var folder = Path.Combine(RepositoryRoot(), WorkflowFolder);
        var unpinned = WorkflowPatterns.SelectMany(pattern => Directory.EnumerateFiles(folder, pattern))
            .SelectMany(path => UsesLine().Matches(File.ReadAllText(path))
                .Select(match => match.Groups["target"].Value)
                .Where(target => !target.StartsWith("./", StringComparison.Ordinal) && !PinnedTarget().IsMatch(target))
                .Select(target => $"{Path.GetFileName(path)}: {target}"))
            .ToList();

        unpinned.ShouldBeEmpty();
    }

    [Test]
    public void The_bundle_workflow_starts_only_by_hand_and_only_reads_the_repository()
    {
        var workflow = WithoutCommentLines(Workflow());

        TopLevelBlock(workflow, "on").ShouldBe(["  workflow_dispatch:", "    inputs:"]);
        TopLevelBlock(workflow, "permissions").ShouldBe(["  contents: read"]);
        workflow.ShouldNotContain("secrets.", Case.Sensitive);
        workflow.ShouldNotContain("secrets:", Case.Sensitive);
        workflow.ShouldNotContain("continue-on-error");
    }

    [Test]
    public void The_bundle_workflow_builds_both_windows_targets_natively_and_runs_the_tests()
    {
        var workflow = WithoutCommentLines(Workflow());

        workflow.ShouldContain("rid: win-x64");
        workflow.ShouldContain("runner: windows-latest");
        workflow.ShouldContain("rid: win-arm64");
        workflow.ShouldContain("runner: windows-11-arm");
        ScriptCall().IsMatch(workflow).ShouldBeTrue("a run line that calls the bundle script");
        TestCall().IsMatch(workflow).ShouldBeTrue("a run line that starts with dotnet test Klacks.Distill.Tests");
    }

    [Test]
    public void The_install_job_installs_the_built_bundle_checks_it_and_uninstalls_it_under_windows_powershell()
    {
        var workflow = WithoutCommentLines(Workflow());
        var job = workflow[workflow.IndexOf("\n  install:\n", StringComparison.Ordinal)..];

        job.ShouldContain("    needs: build\n");
        job.ShouldContain("name: distill-bundle-${{ matrix.rid }}");
        job.ShouldContain("runner: windows-11-arm");
        job.ShouldNotContain("shell: pwsh");
        foreach (var script in new[] { "Install-DistillPackage.ps1", "Get-DistillDiagnostics.ps1" }.Concat(CiScriptSteps.Keys))
        {
            job.ShouldContain(script, Case.Sensitive);
        }

        job.ShouldNotContain("Get-FileHash", Case.Sensitive, "the state of a re-install is taken by ci/Get-DistillInstallState.ps1");
        var ciFolder = Path.Combine(RepositoryRoot(), "deploy", "windows", "ci");
        foreach (var (script, marks) in CiScriptSteps)
        {
            var text = WithoutCommentLines(File.ReadAllText(Path.Combine(ciFolder, script)));
            foreach (var mark in marks)
            {
                text.ShouldContain(mark, Case.Sensitive, script);
            }
        }
    }

    [Test]
    public void The_installer_jobs_build_both_flavours_for_both_targets_and_test_each_setup_also_without_dotnet()
    {
        var workflow = WithoutCommentLines(Workflow());
        var build = Job(workflow, "installer-build");
        var installer = Job(workflow, "installer");

        build.ShouldContain("    needs: build\n");
        build.ShouldContain("        rid: [win-x64, win-arm64]\n");
        build.ShouldContain("        flavour: [web, store]\n");
        build.ShouldContain("    runs-on: windows-latest\n");
        build.ShouldContain("New-DistillPackage.ps1 -Rid $env:RID -BundleDirectory $bundle -OutputDirectory $out -Flavour $env:FLAVOUR -BuildInstaller", Case.Sensitive);
        installer.ShouldContain("    needs: installer-build\n");
        foreach (var label in InstallerLegs)
        {
            installer.ShouldContain($"          - label: {label}\n", Case.Sensitive);
        }

        Regex.Count(installer, "hide-runtime: true").ShouldBe(2);
        installer.ShouldContain("runner: windows-11-arm");
        foreach (var job in new[] { build, installer })
        {
            job.ShouldNotContain("shell: pwsh");
        }

        foreach (var script in InstallerCiScripts)
        {
            installer.ShouldContain(script, Case.Sensitive);
        }

        installer.ShouldContain("-ExpectedExitCode 7 -HoldPort 5080", Case.Sensitive);
        installer.ShouldContain("-ExpectedExitCode 1", Case.Sensitive);
        installer.ShouldContain("Test-DistillSetupUninstall.ps1 -RemoveData", Case.Sensitive);
        installer.ShouldContain("Test-DistillSetupUninstall.ps1 -LogPath", Case.Sensitive);
        var ciFolder = Path.Combine(RepositoryRoot(), "deploy", "windows", "ci");
        WithoutCommentLines(File.ReadAllText(Path.Combine(ciFolder, "Invoke-DistillSetup.ps1"))).ShouldContain("'/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'", Case.Sensitive);
        WithoutCommentLines(File.ReadAllText(Path.Combine(ciFolder, "Test-DistillSetupUninstall.ps1"))).ShouldContain("$arguments += '/REMOVEDATA'", Case.Sensitive);
        WithoutCommentLines(File.ReadAllText(Path.Combine(ciFolder, "Test-DistillSetupCode.ps1"))).ShouldContain("-PrintUrlOnly", Case.Sensitive);
    }

    private static readonly string[] InstallerLegs = ["x64-web", "arm64-web", "x64-store", "arm64-store", "x64-web-no-runtime", "x64-store-no-runtime"];

    private static readonly string[] InstallerCiScripts =
    [
        "Invoke-DistillSetup.ps1", "Test-DistillInstallation.ps1", "Test-DistillSetupCode.ps1", "Get-DistillInstallState.ps1",
        "Test-DistillReinstall.ps1 -SetupPath", "Test-DistillSetupUninstall.ps1", "Hide-DistillRuntime.ps1", "Test-DistillRuntimeInstalled.ps1",
        "Test-DistillSetupRefused.ps1",
    ];

    /// <summary>The text of one top-level job, from its key to the next job.</summary>
    private static string Job(string workflow, string name)
    {
        var start = workflow.IndexOf($"\n  {name}:\n", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, name);
        var next = NextJob().Match(workflow, start + 1);
        return next.Success ? workflow[start..next.Index] : workflow[start..];
    }

    /// <summary>The CI scripts the install job runs, each with what it must do (the step logic lives there, not inline).</summary>
    private static readonly Dictionary<string, string[]> CiScriptSteps = new(StringComparer.Ordinal)
    {
        ["New-DistillCiPackage.ps1"] = ["Save-DistillPayload.ps1"],
        ["Test-DistillInstallation.ps1"] = ["Get-DistillHealthUrl", "Win32_Service", "rolsuper"],
        ["Get-DistillInstallState.ps1"] = ["Get-FileHash", "Get-DistillClusterPort"],
        ["Test-DistillReinstall.ps1"] = ["Install-DistillPackage.ps1", "Get-DistillInstallState.ps1", "Get-DistillHealthUrl"],
        ["Test-DistillUninstall.ps1"] = ["Uninstall-Distill.ps1", "-RemoveData"],
    };

    [Test]
    public void Every_job_that_compiles_the_api_checks_out_the_klacks_common_submodule()
    {
        var compiling = new List<string>();
        foreach (var file in WorkflowPatterns.SelectMany(pattern => Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), WorkflowFolder), pattern)))
        {
            var workflow = WithoutCommentLines(File.ReadAllText(file));
            var jobs = workflow[workflow.IndexOf("\njobs:\n", StringComparison.Ordinal)..];
            foreach (Match match in NextJob().Matches(jobs))
            {
                var name = match.Value.Trim().TrimEnd(':');
                var job = Job(jobs, name);
                if (ApiBuildMarks.Any(mark => job.Contains(mark, StringComparison.Ordinal)))
                {
                    compiling.Add($"{Path.GetFileName(file)}:{name}");
                    job.ShouldContain("          submodules: true\n", Case.Sensitive, $"{Path.GetFileName(file)}:{name}");
                }
            }
        }

        compiling.ShouldBe(["distill-windows-bundle.yml:build", "distill-windows-bundle.yml:test", "plugin-sign.yml:sign"], ignoreOrder: true);
    }

    private static readonly string[] ApiBuildMarks =
        ["build-windows-bundle.ps1", "dotnet test Klacks.Distill.Tests", "Klacks.Distill.PluginKit.Cli.csproj", "Klacks.Distill.Api.csproj"];

    [Test]
    public void The_bundle_script_builds_no_helper_program()
    {
        var script = WithoutCommentLines(File.ReadAllText(Path.Combine(RepositoryRoot(), BundleScript)));

        HelperBuildMarks.Where(mark => script.Contains(mark, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    private static List<string> TopLevelBlock(string workflow, string key)
    {
        var lines = workflow.Replace("\r\n", "\n").Split('\n');
        var start = Array.IndexOf(lines, key + ":");
        start.ShouldBeGreaterThanOrEqualTo(0, $"top-level key '{key}'");
        return lines.Skip(start + 1)
            .TakeWhile(line => line.Length == 0 || line.StartsWith(' '))
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal) && !line.StartsWith("      ", StringComparison.Ordinal))
            .ToList();
    }

    [GeneratedRegex(@"^\s*&\s*\.\\deploy\\windows\\build-windows-bundle\.ps1\s", RegexOptions.Multiline)]
    private static partial Regex ScriptCall();

    [GeneratedRegex(@"^\s*(?:-\s+)?run:\s*dotnet test Klacks\.Distill\.Tests\s", RegexOptions.Multiline)]
    private static partial Regex TestCall();

    [GeneratedRegex(@"^\s*#")]
    private static partial Regex CommentLine();

    [GeneratedRegex(@"\n  [a-z-]+:\n")]
    private static partial Regex NextJob();

    [GeneratedRegex(@"^\s*(?:-\s+)?uses:\s*(?<target>\S+)", RegexOptions.Multiline)]
    private static partial Regex UsesLine();

    [GeneratedRegex(@"^[\w.-]+/[\w./-]+@[0-9a-f]{40}$")]
    private static partial Regex PinnedTarget();
}
