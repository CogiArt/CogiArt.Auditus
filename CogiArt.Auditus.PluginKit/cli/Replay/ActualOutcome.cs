// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// What the runner did in a replay: a result (which may be JSON null) with the number of messages the host dropped, or an end code.
/// </summary>
/// <param name="Result">The result as JSON when the run ended Ok</param>
/// <param name="Error">The end code when the host ended the run, else null</param>
/// <param name="Dropped">How many returned messages the host dropped</param>
public sealed record ActualOutcome(JsonNode? Result, string? Error, int Dropped)
{
    public static ActualOutcome WithResult(JsonNode? result, int dropped = 0) => new(result, null, dropped);

    public static ActualOutcome Ended(PluginRunOutcome outcome) => new(null, OutcomeCodes.Of(outcome), 0);
}
