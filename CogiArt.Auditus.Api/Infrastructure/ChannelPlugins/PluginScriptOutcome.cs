// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// How one sandbox run ended: the outcome, the plain JSON snapshot of the returned value when it is Ok, the wait a server asked for,
/// and for a run that did not end Ok a reason code: the exception type name or a refusal code.
/// </summary>
/// <param name="Outcome">How the run ended</param>
/// <param name="Result">The snapshot of the returned value, only when Ok</param>
/// <param name="RetryAfterSeconds">The wait the server asked for, or null</param>
/// <param name="Reason">The exception type name or refusal code, or null</param>
internal sealed record PluginScriptOutcome(
    PluginRunOutcome Outcome, JsonElement? Result, int? RetryAfterSeconds = null, string? Reason = null);
