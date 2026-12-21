// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts a pairing with the owner's bot; the answer is null when no bot is stored.
/// </summary>
public sealed record StartBotPairingCommand : IRequest<BotPairingStart?>;
