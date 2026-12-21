// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Packaging;
using CogiArt.Auditus.PluginKit.Cli.Replay;
using Shouldly;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// Every recording of the reference plugins is played against the committed package in the server's real sandbox, over a replay
/// transport: no network and no Node. A recording that differs from what the host does fails with the differences.
/// </summary>
[TestFixture]
public class PluginRecordingReplayTests
{
    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.RecordingCases))]
    public async Task A_recording_passes_against_the_committed_package(string id, string recordingFile)
    {
        var entry = PluginPackageCatalogue.Index().Single(candidate => candidate.Id == id);
        var loaded = PackageSource.Check(File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry)), []);

        var result = await ReplayPlayer.PlayAsync(loaded.Package, RecordingReader.Read(recordingFile), CancellationToken.None);

        result.Differences.ShouldBeEmpty();
    }

    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.PackageCases))]
    public void Every_package_has_recordings_for_all_three_entries(PluginIndexEntry entry)
    {
        var folder = Path.Combine(PluginPackageCatalogue.SourceOf(entry.Id), "recordings");

        var entries = Directory.EnumerateFiles(folder, "*.json").Select(file => RecordingReader.Read(file).Entry).Distinct().ToList();

        entries.ShouldBe([RecordingEntry.Check, RecordingEntry.Read, RecordingEntry.ReadOne], ignoreOrder: true);
    }

    [Test]
    public async Task A_changed_expectation_is_reported_as_a_difference()
    {
        var entry = PluginPackageCatalogue.Index().Single(candidate => candidate.Id == "hacker-news");
        var loaded = PackageSource.Check(File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry)), []);
        var file = Path.Combine(PluginPackageCatalogue.SourceOf("hacker-news"), "recordings", "check-found.json");
        var recording = RecordingReader.Read(file);
        var changed = recording with
        {
            Expect = recording.Expect with { Result = System.Text.Json.Nodes.JsonNode.Parse("""{"userId":"owner","userName":"somebody else"}""") },
        };

        var result = await ReplayPlayer.PlayAsync(loaded.Package, changed, CancellationToken.None);

        result.Passed.ShouldBeFalse();
        result.Differences.ShouldContain(difference => difference.Contains("userName"));
    }

    [Test]
    public async Task A_call_that_is_not_in_the_recording_is_reported_and_ends_the_run()
    {
        var entry = PluginPackageCatalogue.Index().Single(candidate => candidate.Id == "hacker-news");
        var loaded = PackageSource.Check(File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry)), []);
        var recording = RecordingReader.Read(Path.Combine(PluginPackageCatalogue.SourceOf("hacker-news"), "recordings", "first-run.json"));
        var without = recording with { Calls = recording.Calls.Take(recording.Calls.Count - 1).ToList() };

        var result = await ReplayPlayer.PlayAsync(loaded.Package, without, CancellationToken.None);

        result.Passed.ShouldBeFalse();
        result.Differences.ShouldContain(difference => difference.Contains("not at this position"));
    }
}
