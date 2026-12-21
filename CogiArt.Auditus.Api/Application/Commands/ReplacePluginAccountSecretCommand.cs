// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Replaces the secret fields of a channel plugin account when the plugin's <c>check</c> answers the same user.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="Input">The new secret values</param>
public sealed record ReplacePluginAccountSecretCommand(Guid AccountId, PluginSecretInput Input) : IRequest<ReplacePluginSecretOutcome>;
