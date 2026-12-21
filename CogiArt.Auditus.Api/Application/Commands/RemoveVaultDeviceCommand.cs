// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes a revoked browser from the list of paired browsers for good.
/// </summary>
/// <param name="Id">The device id</param>
public sealed record RemoveVaultDeviceCommand(Guid Id) : IRequest<RemoveVaultDeviceResult>;
