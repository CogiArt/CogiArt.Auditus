// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes a revoked browser from the list of paired browsers for good.
/// </summary>
/// <param name="Id">The device id</param>
public sealed record RemoveVaultDeviceCommand(Guid Id) : IRequest<RemoveVaultDeviceResult>;
