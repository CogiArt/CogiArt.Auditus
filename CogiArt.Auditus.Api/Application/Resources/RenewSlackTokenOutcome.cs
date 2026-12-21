// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="MissingScopes">Scope names, only for <see cref="RenewSlackTokenResult.MissingScopes"/></param>
/// <param name="RetryAfterSeconds">Seconds Slack asked to wait, only for <see cref="RenewSlackTokenResult.RateLimited"/></param>
public sealed record RenewSlackTokenOutcome(RenewSlackTokenResult Result, IReadOnlyList<string> MissingScopes, int? RetryAfterSeconds);
