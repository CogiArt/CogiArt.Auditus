// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Revokes a paired browser extension. The answer is false when no device has this id.
/// </summary>
public sealed record RevokeVaultDeviceCommand(Guid Id) : IRequest<bool>;
