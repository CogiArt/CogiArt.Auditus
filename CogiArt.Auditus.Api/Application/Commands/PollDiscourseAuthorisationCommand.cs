// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Polls a pending Discourse authorisation; the answer is null when the attempt is unknown or already ended.
/// </summary>
/// <param name="AttemptId">The attempt id the start answer gave</param>
public sealed record PollDiscourseAuthorisationCommand(Guid AttemptId) : IRequest<DiscourseAuthorisationStatus?>;
