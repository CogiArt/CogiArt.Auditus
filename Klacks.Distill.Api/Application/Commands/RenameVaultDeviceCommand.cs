// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Gives a paired browser the owner's label (the name of its computer, for example "Dev-PC").
/// </summary>
/// <param name="Id">The device id</param>
/// <param name="Label">The label the owner typed</param>
public sealed record RenameVaultDeviceCommand(Guid Id, string? Label) : IRequest<RenameVaultDeviceResult>;
