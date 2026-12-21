// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Reserves a vault entry for a service key and returns its server-assigned id.
/// </summary>
/// <param name="Input">The service key of the new entry</param>
public sealed record ReserveVaultEntryCommand(ReserveVaultEntryInput Input) : IRequest<ReserveVaultEntryOutcome>;
