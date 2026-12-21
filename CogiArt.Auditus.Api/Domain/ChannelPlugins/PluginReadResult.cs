// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The result of a plugin's <c>read</c>. When <see cref="Outcome"/> is not Ok there are no messages and the state must not be
/// stored. The state is stored only after the messages were stored.
/// </summary>
/// <param name="Outcome">How the run ended</param>
/// <param name="Messages">The valid, cleaned messages in the window, at most the run's message limit</param>
/// <param name="State">The new state (at most 2,000 characters), or null</param>
/// <param name="Complete">False when the plugin said it has more, or when messages over the limit were cut</param>
/// <param name="Dropped">How many messages were malformed, duplicate, outside the window or over the limit</param>
/// <param name="RetryAfterSeconds">The wait the server asked for when rate limited, or null</param>
public sealed record PluginReadResult(
    PluginRunOutcome Outcome, IReadOnlyList<PluginMessage> Messages, string? State, bool Complete, int Dropped, int? RetryAfterSeconds = null)
{
    public static PluginReadResult Ended(PluginRunOutcome outcome, int? retryAfterSeconds = null) =>
        new(outcome, [], null, false, 0, retryAfterSeconds);
}
