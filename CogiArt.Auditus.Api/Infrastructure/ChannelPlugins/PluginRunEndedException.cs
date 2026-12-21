// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Ends a plugin run from the host (a 401, a 429, a transport failure, a limit, a refused call). It is a CLR exception, so the
/// script's try, catch and finally never see it. The message is fixed and names the outcome only.
/// </summary>
/// <param name="outcome">How the run ends</param>
/// <param name="retryAfterSeconds">The wait the server asked for, or null</param>
internal sealed class PluginRunEndedException(PluginRunOutcome outcome, int? retryAfterSeconds = null) : Exception(outcome.ToString())
{
    internal PluginRunOutcome Outcome { get; } = outcome;

    internal int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
