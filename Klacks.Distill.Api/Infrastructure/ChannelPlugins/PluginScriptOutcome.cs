// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// How one sandbox run ended: the outcome, the plain JSON snapshot of the returned value when it is Ok, the wait a server asked for,
/// and for a failure caused by an exception its type name only.
/// </summary>
/// <param name="Outcome">How the run ended</param>
/// <param name="Result">The snapshot of the returned value, only when Ok</param>
/// <param name="RetryAfterSeconds">The wait the server asked for, or null</param>
/// <param name="ExceptionType">The type name of the exception that failed the run, or null</param>
internal sealed record PluginScriptOutcome(
    PluginRunOutcome Outcome, JsonElement? Result, int? RetryAfterSeconds = null, string? ExceptionType = null);
