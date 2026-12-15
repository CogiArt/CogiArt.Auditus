// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Checks the given field values through the plugin's <c>check</c> and stores a new channel plugin account.
/// </summary>
/// <param name="Input">The plugin, the field values and the display choices</param>
public sealed record CreatePluginAccountCommand(PluginAccountInput Input) : IRequest<CreatePluginAccountOutcome>;
