// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Gives a paired browser the owner's label (the name of its computer, for example "Dev-PC").
/// </summary>
/// <param name="Id">The device id</param>
/// <param name="Label">The label the owner typed</param>
public sealed record RenameVaultDeviceCommand(Guid Id, string? Label) : IRequest<RenameVaultDeviceResult>;
