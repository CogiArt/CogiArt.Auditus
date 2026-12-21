// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Lets a stopped helper start again («Erneut versuchen»).
/// </summary>
/// <param name="AccountId">The linked-device account</param>
public sealed record RestartLinkedDeviceHelperCommand(Guid AccountId) : IRequest<RestartHelperResult>;
