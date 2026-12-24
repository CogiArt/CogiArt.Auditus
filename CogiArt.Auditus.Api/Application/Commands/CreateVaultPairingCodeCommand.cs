// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Creates the one-time pairing code of the channel vault and returns it once; a new code replaces the waiting one.
/// </summary>
public sealed record CreateVaultPairingCodeCommand(Guid SessionId) : IRequest<VaultPairingCodeCreated?>;
