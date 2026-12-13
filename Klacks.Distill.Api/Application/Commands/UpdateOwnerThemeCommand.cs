// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the owner's colour theme. Answers whether it was stored (false: not one of the themes of the web UI).
/// </summary>
/// <param name="Input">The chosen theme</param>
public sealed record UpdateOwnerThemeCommand(OwnerThemeInput Input) : IRequest<bool>;
