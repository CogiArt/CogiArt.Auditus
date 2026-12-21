// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Deletes a vault entry. The answer is false when no entry has this id.
/// </summary>
/// <param name="Id">The id of the entry</param>
public sealed record DeleteVaultEntryCommand(Guid Id) : IRequest<bool>;
