// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Runs one exported function of a channel plugin in a fresh sandbox (design section 3). A run never throws: every end is a typed
/// outcome (ok, sign-in required, rate limited, unavailable, time limit, failed); only a cancellation by the caller propagates.
/// </summary>
public interface IChannelPluginRunner
{
    /// <summary>
    /// Runs <c>check(ctx)</c>: who the credential belongs to.
    /// </summary>
    /// <param name="input">Package, settings and secrets; the account is ignored</param>
    /// <param name="cancellationToken">Cancels the run</param>
    Task<PluginCheckResult> CheckAsync(PluginRunInput input, CancellationToken cancellationToken);

    /// <summary>
    /// Runs <c>read(ctx)</c>: the messages addressed to the owner since <paramref name="sinceUtc"/>.
    /// </summary>
    /// <param name="input">Package, settings, secrets and the account identity</param>
    /// <param name="state">The state the plugin returned last time, or null</param>
    /// <param name="sinceUtc">The oldest message time that is still wanted, Kind Utc; older messages are dropped</param>
    /// <param name="maxMessages">The most messages wanted, 1 to <see cref="ChannelPluginLimits.MaxMessages"/></param>
    /// <param name="cancellationToken">Cancels the run</param>
    Task<PluginReadResult> ReadAsync(
        PluginRunInput input, string? state, DateTime sinceUtc, int maxMessages, CancellationToken cancellationToken);

    /// <summary>
    /// Runs <c>readOne(ctx, id, conversation)</c>: one message again, or none when it is gone.
    /// </summary>
    /// <param name="input">Package, settings, secrets and the account identity</param>
    /// <param name="id">The plugin's message id</param>
    /// <param name="conversation">The conversation id, or null</param>
    /// <param name="cancellationToken">Cancels the run</param>
    Task<PluginReadOneResult> ReadOneAsync(PluginRunInput input, string id, string? conversation, CancellationToken cancellationToken);
}
