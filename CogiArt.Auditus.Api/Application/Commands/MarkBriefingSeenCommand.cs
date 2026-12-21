// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Moves the mark of the owner's last look at the briefing forward.
/// </summary>
/// <param name="UntilUtc">The end of the window the shown briefing was read for; null for now</param>
public sealed record MarkBriefingSeenCommand(DateTimeOffset? UntilUtc) : IRequest;
