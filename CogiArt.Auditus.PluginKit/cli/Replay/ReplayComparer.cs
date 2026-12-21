// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Compares what a recording expects with what the server's runner did and writes the differences in plain sentences: the calls the
/// plugin made, how the run ended, the result (messages, state, completeness), the notes, and messages the host dropped.
/// </summary>
public static class ReplayComparer
{
    private const string StateJsonKey = "stateJson";
    private const string StateKey = "state";

    /// <param name="recording">The recording</param>
    /// <param name="transport">The transport that served the calls</param>
    /// <param name="actual">What the runner returned</param>
    /// <param name="notes">The codes the script passed to <c>ctx.note</c></param>
    /// <param name="hostLog">The lines the runner logged</param>
    public static List<string> Compare(
        Recording recording, ReplayTransport transport, ActualOutcome actual, IReadOnlyList<string> notes, IReadOnlyList<string> hostLog)
    {
        var differences = new List<string>(transport.Failures);
        if (!transport.Mismatched)
        {
            differences.AddRange(Outcome(recording.Expect, actual));
            if (actual.Error is null)
            {
                differences.AddRange(transport.UnusedCalls.Select(call => $"The recording expects call {call.Number} (route {call.Route}), but the plugin never made it."));
            }
        }

        if (recording.Expect.Notes is { } expectedNotes && !expectedNotes.SequenceEqual(notes, StringComparer.Ordinal))
        {
            differences.Add($"The notes differ: expected [{string.Join(", ", expectedNotes)}], got [{string.Join(", ", notes)}].");
        }

        if (differences.Count > 0)
        {
            differences.AddRange(hostLog.Select(line => "Host log: " + line));
        }

        return differences;
    }

    private static IEnumerable<string> Outcome(RecordedExpectation expect, ActualOutcome actual)
    {
        if (actual.Error is not null)
        {
            return expect.Error == actual.Error
                ? []
                : [$"The run ended with {actual.Error}, but the recording expects {expect.Error ?? "a result"}."];
        }

        if (expect.Error is not null)
        {
            return [$"The run returned a result, but the recording expects the end {expect.Error}."];
        }

        var differences = ResultDifferences(expect.Result, actual.Result).ToList();
        if (actual.Dropped > 0)
        {
            differences.Add($"The host dropped {actual.Dropped} of the messages the script returned (malformed, a repeat, older than sinceUtc, in the future, or over the limit).");
        }

        return differences;
    }

    private static IEnumerable<string> ResultDifferences(JsonNode? expected, JsonNode? actual)
    {
        if (expected is JsonObject wanted && actual is JsonObject got && wanted.ContainsKey(StateJsonKey))
        {
            wanted = (JsonObject)wanted.DeepClone();
            got = (JsonObject)got.DeepClone();
            var problems = new List<string>();
            var state = got[StateKey]?.GetValue<string>();
            try
            {
                got[StateKey] = state is null ? null : JsonNode.Parse(state);
            }
            catch (JsonException)
            {
                got[StateKey] = state;
                problems.Add("The state is not JSON, but the recording expects stateJson.");
            }

            wanted[StateKey] = wanted[StateJsonKey]?.DeepClone();
            wanted.Remove(StateJsonKey);
            return problems.Concat(JsonDifferences.Between(wanted, got));
        }

        return JsonDifferences.Between(expected, actual);
    }
}
