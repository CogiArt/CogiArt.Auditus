// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The supply chain of the Windows bundle (installer package P2): every action of every workflow of this repository is pinned to a full
/// commit SHA; the bundle workflow starts only by hand, reads the repository and nothing more, uses no secret, builds both Windows
/// runtime identifiers on native runners and runs the .NET tests; the bundle script builds neither the WhatsApp nor the Signal helper.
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
