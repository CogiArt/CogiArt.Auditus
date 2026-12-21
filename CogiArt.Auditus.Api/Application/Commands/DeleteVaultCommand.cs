// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Deletes every entry and the vault row; paired devices stay and see a new, empty vault.
/// </summary>
public sealed record DeleteVaultCommand : IRequest;
