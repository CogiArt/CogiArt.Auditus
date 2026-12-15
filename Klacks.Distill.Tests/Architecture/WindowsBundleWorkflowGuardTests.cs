// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The supply chain of the Windows bundle (installer package P2): every action of every workflow of this repository is pinned to a full
/// commit SHA; the bundle workflow starts only by hand, reads the repository and nothing more, uses no secret, builds both Windows
/// runtime identifiers on native runners and runs the .NET tests; the bundle script builds neither the WhatsApp nor the Signal helper;
/// the install job (P3) installs the built bundle of each target under Windows PowerShell 5.1, checks /health and uninstalls it.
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

    [GeneratedRegex(@"^\s*(?:-\s+)?uses:\s*(?<target>\S+)", RegexOptions.Multiline)]
    private static partial Regex UsesLine();

    [GeneratedRegex(@"^[\w.-]+/[\w./-]+@[0-9a-f]{40}$")]
    private static partial Regex PinnedTarget();
}
