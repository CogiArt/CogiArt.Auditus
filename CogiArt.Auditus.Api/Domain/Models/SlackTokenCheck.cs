// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The result of checking a Slack user token: valid (with the identity it belongs to), refused by Slack, valid but lacking scopes
/// (the scope names are Auditus' own, never Slack's text), rate limited (with the seconds to wait) or Slack not usable. Never holds
/// the token.
/// </summary>
public sealed record SlackTokenCheck(SlackTokenCheckKind Kind, SlackIdentity? Identity, IReadOnlyList<string> MissingScopes, int? RetryAfterSeconds)
{
    public static SlackTokenCheck Valid(SlackIdentity identity) => new(SlackTokenCheckKind.Valid, identity, [], null);

    public static SlackTokenCheck Refused() => new(SlackTokenCheckKind.Refused, null, [], null);

    public static SlackTokenCheck Missing(IReadOnlyList<string> scopes) => new(SlackTokenCheckKind.MissingScopes, null, scopes, null);

    public static SlackTokenCheck Limited(int retryAfterSeconds) => new(SlackTokenCheckKind.RateLimited, null, [], retryAfterSeconds);

    public static SlackTokenCheck Unavailable() => new(SlackTokenCheckKind.Unavailable, null, [], null);
}
