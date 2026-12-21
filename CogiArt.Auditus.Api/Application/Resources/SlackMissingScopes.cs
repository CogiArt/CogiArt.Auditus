// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of a 412: the scope names of the manifest the token lacks. Not secret; Auditus' own names, not Slack's text.
/// </summary>
public sealed record SlackMissingScopes(IReadOnlyList<string> MissingScopes);
