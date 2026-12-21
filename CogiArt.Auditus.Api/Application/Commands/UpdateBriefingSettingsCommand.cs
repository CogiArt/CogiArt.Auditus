// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Stores the switch of the briefing sentence and the pause of the briefing; the sentence follows from the next distilled note on.
/// </summary>
/// <param name="Input">Validated switch and pause</param>
public sealed record UpdateBriefingSettingsCommand(BriefingSettingsInput Input) : IRequest;
