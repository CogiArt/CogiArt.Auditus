// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Checks the pasted access token at the owner's Mastodon instance and stores a new Mastodon account for it.
/// </summary>
public sealed record CreateMastodonAccountCommand(MastodonAccountInput Input) : IRequest<CreateMastodonAccountOutcome>;
