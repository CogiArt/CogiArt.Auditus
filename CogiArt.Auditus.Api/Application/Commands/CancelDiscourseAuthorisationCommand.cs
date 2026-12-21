// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Cancels a pending Discourse authorisation; an unknown attempt is ignored.
/// </summary>
/// <param name="AttemptId">The attempt id the start answer gave</param>
public sealed record CancelDiscourseAuthorisationCommand(Guid AttemptId) : IRequest;
