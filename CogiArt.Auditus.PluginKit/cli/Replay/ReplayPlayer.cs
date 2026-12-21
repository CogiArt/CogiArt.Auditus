// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Plays one recording through the real sandbox: the server's <see cref="ChannelPluginRunner"/> runs the plugin's script with the
/// recording's settings, state and clock, over a <see cref="ReplayTransport"/> instead of the network, with a dummy value for every
/// secret field (the script never sees it). The result the host returns after its output rules is compared with the recording.
/// </summary>
public static class ReplayPlayer
{
    private const string DummySecretPrefix = "replay-secret-";
    private const string DummySecretSuffix = "-7f3a91c04be2d658";
    private const string NoAccountWord = "The recording has no account, but this entry needs one.";

    /// <param name="package">The validated package</param>
    /// <param name="recording">The recording to play</param>
    /// <param name="cancellationToken">Cancels the run</param>
    public static async Task<ReplayResult> PlayAsync(ChannelPluginPackage package, Recording recording, CancellationToken cancellationToken)
    {
        var differences = SettingsProblems(package.Manifest, recording);
        var missingRoutes = recording.Calls
            .Where(call => package.Manifest.Routes.All(route => route.Name != call.Route))
            .Select(call => $"The recording lists a call of the route {call.Route}, which the manifest does not declare.");
        differences.AddRange(missingRoutes);
        if (recording.Entry != RecordingEntry.Check && recording.Account is null)
        {
            differences.Add(NoAccountWord);
        }

        if (differences.Count > 0)
        {
            return new ReplayResult(differences);
        }

        var transport = new ReplayTransport(package.Manifest, recording);
        using var clients = new StandalonePluginHttpClientFactory(transport);
        var notes = new List<string>();
        var log = new RunLog();
        var runner = new ChannelPluginRunner(
            clients, new FixedTimeProvider(recording.NowUtc), log, ChannelPluginRunOptions.Default with { NoteSink = notes.Add });
        var secrets = new PluginSecretValues(package.Manifest.Fields
            .Where(field => field.Type == PluginFieldType.Secret)
            .ToDictionary(field => field.Key, field => DummySecretPrefix + field.Key + DummySecretSuffix, StringComparer.Ordinal));
        var input = new PluginRunInput(package, recording.Settings, secrets, recording.Account);

        var actual = await RunAsync(runner, input, recording, transport, cancellationToken);
        return new ReplayResult(ReplayComparer.Compare(recording, transport, actual, notes, log.Lines));
    }

    private static async Task<ActualOutcome> RunAsync(
        ChannelPluginRunner runner, PluginRunInput input, Recording recording, ReplayTransport transport, CancellationToken cancellationToken)
    {
        switch (recording.Entry)
        {
            case RecordingEntry.Check:
                var check = await runner.CheckAsync(input, cancellationToken);
                if (check.Outcome == PluginRunOutcome.Ok)
                {
                    return ActualOutcome.WithResult(ResultJson.Identity(check.Account!));
                }

                return check.Outcome == PluginRunOutcome.SignInRequired && !transport.ServedUnauthorized
                    ? ActualOutcome.WithResult(null)
                    : ActualOutcome.Ended(check.Outcome);
            case RecordingEntry.Read:
                var read = await runner.ReadAsync(input, recording.State, recording.SinceUtc, recording.MaxMessages, cancellationToken);
                return read.Outcome == PluginRunOutcome.Ok
                    ? ActualOutcome.WithResult(ResultJson.Read(read), read.Dropped)
                    : ActualOutcome.Ended(read.Outcome);
            default:
                var one = await runner.ReadOneAsync(input, recording.Id!, recording.Conversation, cancellationToken);
                return one.Outcome == PluginRunOutcome.Ok
                    ? ActualOutcome.WithResult(one.Message is null ? null : ResultJson.Message(one.Message))
                    : ActualOutcome.Ended(one.Outcome);
        }
    }

    private static List<string> SettingsProblems(PluginManifest manifest, Recording recording)
    {
        var problems = new List<string>();
        foreach (var key in recording.Settings.Keys)
        {
            var field = manifest.Fields.FirstOrDefault(candidate => candidate.Key == key);
            if (field is null)
            {
                problems.Add($"The settings of the recording hold the unknown field {key}.");
            }
            else if (field.Type == PluginFieldType.Secret)
            {
                problems.Add($"The settings of the recording hold the secret field {key}. A recording never holds a secret.");
            }
        }

        problems.AddRange(manifest.Fields
            .Where(field => field.Type != PluginFieldType.Secret && field.Required && !recording.Settings.ContainsKey(field.Key))
            .Select(field => $"The settings of the recording lack the required field {field.Key}."));
        return problems;
    }
}
