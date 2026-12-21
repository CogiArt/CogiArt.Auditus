// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists the passkeys of the owner, the oldest first.
/// </summary>
public sealed record ListPasskeysQuery : IRequest<IReadOnlyList<PasskeyResource>>;
