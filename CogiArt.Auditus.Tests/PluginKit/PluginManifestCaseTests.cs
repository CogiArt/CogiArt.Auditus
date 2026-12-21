// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Tests.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// The shared manifest cases of the kit are judged by the real package reader of the server; the kit schema and its lint are held to
/// the same verdicts by the kit's Node tests.
/// </summary>
[TestFixture]
public class PluginManifestCaseTests
{
    private static readonly PluginPackageReader Reader = new(null, new PluginScriptShape());

    [TestCaseSource(typeof(PluginManifestCases), nameof(PluginManifestCases.All))]
    public void The_server_gives_the_verdict_of_the_case(string manifest, string verdict)
    {
        var result = Reader.Read(PluginZip.WithManifest(manifest));

        var actual = result.Refusal is { } refusal ? PluginPackageRefusalWords.Of(refusal) : PluginManifestCases.ValidVerdict;
        actual.ShouldBe(verdict);
    }

    [Test]
    public void The_cases_cover_every_refusal_word_a_manifest_can_cause()
    {
        var verdicts = PluginManifestCases.All().Select(testCase => (string)testCase.Arguments[1]!).ToHashSet(StringComparer.Ordinal);

        foreach (var word in new[]
        {
            "manifestInvalid", "formatUnsupported", "typeLanguage", "typeUnknown", "apiTooNew", "invalidId", "invalidVersion",
            "invalidText", "invalidField", "invalidRoute", "invalidHost", "invalidAuth", "invalidOpenLink",
        })
        {
            verdicts.ShouldContain(word);
        }
    }

    [Test]
    public void Every_built_in_channel_name_has_a_case_and_is_in_the_kit_lint()
    {
        var lint = File.ReadAllText(Path.Combine(PluginManifestCases.Folder, "..", "test", "replay.mjs")).ToUpperInvariant();

        foreach (var name in Enum.GetNames<SourceKind>().Concat(Enum.GetNames<MessagePlatform>()).Distinct(StringComparer.Ordinal))
        {
            File.Exists(Path.Combine(PluginManifestCases.Folder, "name-builtin-" + name.ToLowerInvariant() + ".json")).ShouldBeTrue(name);
            lint.ShouldContain("'" + name.ToUpperInvariant() + "'");
        }
    }
}
