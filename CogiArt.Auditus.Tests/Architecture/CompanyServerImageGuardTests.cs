// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The company-server image: every base image is pinned by digest, the final stage runs as the unprivileged user "app", no build
/// argument or environment variable carries a secret, the Go image matches the toolchain pinned in go.mod, and the build context
/// leaves out secrets, local settings and build output.
/// </summary>
[TestFixture]
public partial class CompanyServerImageGuardTests
{
    private static string RepositoryRoot() => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Dockerfile() =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "company-server", "docker", "Dockerfile")).Replace("\r\n", "\n");

    [Test]
    public void Every_base_image_is_pinned_by_digest()
    {
        var unpinned = Dockerfile().Split('\n')
            .Where(line => line.StartsWith("FROM ", StringComparison.Ordinal) && !line.StartsWith("FROM scratch", StringComparison.Ordinal))
            .Where(line => !DigestPattern().IsMatch(line))
            .ToList();

        unpinned.ShouldBeEmpty();
    }

    [Test]
    public void The_final_stage_runs_as_app_and_never_switches_back_to_root()
    {
        var text = Dockerfile();
        var finalStage = text[text.LastIndexOf("\nFROM ", StringComparison.Ordinal)..];

        finalStage.ShouldContain("\nUSER app\n");
        finalStage.ShouldNotContain("USER root");
        finalStage.ShouldNotContain("USER 0");
    }

    [Test]
    public void No_build_argument_or_environment_variable_names_a_secret()
    {
        var offenders = Dockerfile().Split('\n')
            .Where(line => line.StartsWith("ARG ", StringComparison.Ordinal) || line.StartsWith("ENV ", StringComparison.Ordinal))
            .Where(line => SecretNamePattern().IsMatch(line))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_go_image_matches_the_toolchain_of_the_helpers()
    {
        var goMod = File.ReadAllText(Path.Combine(RepositoryRoot(), "CogiArt.Auditus.Helpers", "go.mod")).Replace("\r\n", "\n");
        var toolchain = ToolchainPattern().Match(goMod).Groups["version"].Value;

        toolchain.ShouldNotBeNullOrEmpty();
        Dockerfile().ShouldContain($"FROM golang:{toolchain}-");
    }

    [Test]
    public void The_ui_and_api_stages_copy_the_cogiart_common_submodule_and_the_api_publish_carries_it()
    {
        var text = Dockerfile();
        var stages = text.Split("\nFROM ");
        var ui = stages.Single(stage => stage.Contains(" AS ui\n", StringComparison.Ordinal));
        var api = stages.Single(stage => stage.Contains(" AS api\n", StringComparison.Ordinal));

        foreach (var stage in new[] { ui, api })
        {
            stage.ShouldContain("\nCOPY common/CogiArt.Common/README.md common/CogiArt.Common/README.md\n");
        }

        ui.ShouldContain("\nCOPY common/CogiArt.Common/CogiArt.Common.Ui/src/ common/CogiArt.Common/CogiArt.Common.Ui/src/\n");
        api.ShouldContain("\nCOPY common/CogiArt.Common/CogiArt.Common.Api/ common/CogiArt.Common/CogiArt.Common.Api/\n");
        api.ShouldContain("test -s /out/CogiArt.Common.Api.dll");
    }

    [TestCase("**/appsettings.Development.json")]
    [TestCase("**/*.pfx")]
    [TestCase("**/*.env")]
    [TestCase("**/bin")]
    [TestCase("**/obj")]
    [TestCase("**/node_modules")]
    [TestCase(".git")]
    public void The_build_context_leaves_out(string pattern) =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "company-server", "docker", "Dockerfile.dockerignore"))
            .Split('\n').Select(line => line.Trim()).ShouldContain(pattern);

    [GeneratedRegex(@"@sha256:[0-9a-f]{64}(\s|$)")]
    private static partial Regex DigestPattern();

    [GeneratedRegex(@"(?i)(password|secret|api_?key|token|connectionstrings)")]
    private static partial Regex SecretNamePattern();

    [GeneratedRegex(@"^toolchain go(?<version>\d+\.\d+\.\d+)\s*$", RegexOptions.Multiline)]
    private static partial Regex ToolchainPattern();
}
