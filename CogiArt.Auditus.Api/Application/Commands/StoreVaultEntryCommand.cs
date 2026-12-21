// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Stores the ciphertext of a vault entry as its next version.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Input">The new version, the nonce and the ciphertext</param>
public sealed record StoreVaultEntryCommand(Guid Id, StoreVaultEntryInput Input) : IRequest<StoreVaultEntryResult>;
