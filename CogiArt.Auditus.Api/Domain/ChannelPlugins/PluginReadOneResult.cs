// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The result of a plugin's <c>readOne</c>: Ok with a message, or Ok without one when the message is gone (or malformed).
/// </summary>
/// <param name="Outcome">How the run ended</param>
/// <param name="Message">The message, or null</param>
/// <param name="RetryAfterSeconds">The wait the server asked for when rate limited, or null</param>
public sealed record PluginReadOneResult(PluginRunOutcome Outcome, PluginMessage? Message, int? RetryAfterSeconds = null);
