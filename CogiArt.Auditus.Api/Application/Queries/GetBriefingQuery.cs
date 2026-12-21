// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the briefing since the owner's last look and whether it is due.
/// </summary>
public sealed record GetBriefingQuery : IRequest<BriefingAnswer>;
