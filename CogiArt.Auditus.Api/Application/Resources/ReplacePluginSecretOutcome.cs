// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The result of replacing the secret fields of a channel plugin account. Never carries a value of a field or text of the plugin.
/// </summary>
/// <param name="Result">What happened</param>
/// <param name="Field">The key of the refused field, when one is to blame</param>
/// <param name="RetryAfterSeconds">The wait asked for when rate limited, or null</param>
public sealed record ReplacePluginSecretOutcome(ReplacePluginSecretResult Result, string? Field, int? RetryAfterSeconds);
