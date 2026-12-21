// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the full path of the packed vault extension of this installation for one browser family; the answer is null when the
/// installation has none.
/// </summary>
/// <param name="Target">The browser family</param>
public sealed record GetVaultExtensionPackageQuery(VaultExtensionTarget Target) : IRequest<string?>;
