// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The answer to a created Mastodon account. Never carries the token.
/// </summary>
/// <param name="AccountId">The id of the new account in Auditus</param>
/// <param name="InstanceHost">The normalised instance host</param>
/// <param name="Acct">The owner's account name on the instance, with the host for a local account</param>
/// <param name="ScopesProven">True when the instance reported the registered scopes of the token and all are read-only; false when
/// they could not be read, so Auditus never writes but cannot prove that the token is read-only</param>
public sealed record MastodonAccountCreated(Guid AccountId, string InstanceHost, string Acct, bool ScopesProven);
