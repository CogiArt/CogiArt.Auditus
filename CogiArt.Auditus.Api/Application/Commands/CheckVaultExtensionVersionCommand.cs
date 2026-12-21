// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Checks the extension version a signed-in device sent with its request and remembers a well-formed one as the device's last seen
/// version.
/// </summary>
/// <param name="DeviceId">The device the request signed in as</param>
/// <param name="Version">The value of the version header, or null when the request carried none or more than one</param>
public sealed record CheckVaultExtensionVersionCommand(Guid DeviceId, string? Version) : IRequest<VaultExtensionVersionCheck>;
