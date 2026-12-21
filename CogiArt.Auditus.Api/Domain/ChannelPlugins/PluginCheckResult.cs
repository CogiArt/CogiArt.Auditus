// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The result of a plugin's <c>check</c>: the account identity when <see cref="Outcome"/> is Ok.
/// </summary>
/// <param name="Outcome">How the run ended</param>
/// <param name="Account">The identity, only when Ok</param>
/// <param name="RetryAfterSeconds">The wait the server asked for when rate limited, or null</param>
public sealed record PluginCheckResult(PluginRunOutcome Outcome, PluginAccountIdentity? Account, int? RetryAfterSeconds = null);
