// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Asks whether the channel setup guide may open itself now.
/// </summary>
/// <param name="AtStart">The page has just started (a new start of Auditus), the only moment the guide's one comeback may be claimed</param>
public sealed record ClaimChannelSetupAutoOpenCommand(bool AtStart) : IRequest<ChannelSetupAutoOpenAnswer>;
