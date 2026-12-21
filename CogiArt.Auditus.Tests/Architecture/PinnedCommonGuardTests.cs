// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The pin of the CogiArt.Common library (git submodule <c>common/CogiArt.Common</c>). The gitlink is the only pin (no extra pin file):
/// <c>.gitmodules</c> declares exactly this submodule with the public https address, the checked-out library is the commit of the
/// gitlink in the index and has no local change, and <c>docs/klacks-divergences.md</c> names that commit, so every pin change is a
/// reviewed, documented step. <c>deploy/build-release.sh</c> and <c>deploy/windows/build-windows-bundle.ps1</c> check the same gitlink
/// when they build.
/// </summary>
[TestFixture]
public class PinnedCommonGuardTests
{
    private const string SubmodulePath = "common/CogiArt.Common";
    private const string SubmoduleUrl = "https://github.com/CogiArt/CogiArt.Common.git";
    private const string GitlinkMode = "160000";
    private const int CommitLength = 40;
    private static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(30);

    [Test]
    public void Gitmodules_declares_only_the_library_with_its_public_address()
    {
        var lines = File.ReadAllLines(Path.Combine(RepositoryPaths.RepositoryRoot(), ".gitmodules"))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        lines.ShouldBe([$"[submodule \"{SubmodulePath}\"]", $"path = {SubmodulePath}", $"url = {SubmoduleUrl}"]);
    }

    [Test]
    public void The_checked_out_library_is_the_gitlink_commit_without_local_changes()
    {
        var pinned = GitlinkCommit();
        Git(RepositoryPaths.CommonRoot(), "rev-parse", "HEAD").ShouldBe(pinned);
        Git(RepositoryPaths.CommonRoot(), "status", "--porcelain").ShouldBeEmpty();
    }

    [Test]
    public void The_divergences_document_names_the_pinned_commit()
    {
        var document = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "docs", "klacks-divergences.md"));

        document.ShouldContain(GitlinkCommit());
    }

    private static string GitlinkCommit()
    {
        var entry = Git(RepositoryPaths.RepositoryRoot(), "ls-files", "--stage", "--", SubmodulePath);
        var fields = entry.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        fields.Length.ShouldBe(4, $"no single index entry for {SubmodulePath}: '{entry}'");
        fields[0].ShouldBe(GitlinkMode, $"{SubmodulePath} is no submodule");
        fields[1].Length.ShouldBe(CommitLength);
        return fields[1];
    }

    private static string Git(string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("git could not be started.");
        var output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit(GitTimeout).ShouldBeTrue("git did not finish");
        process.ExitCode.ShouldBe(0, $"git {string.Join(' ', arguments)} failed in {workingDirectory}");
        return output.Trim();
    }
}
