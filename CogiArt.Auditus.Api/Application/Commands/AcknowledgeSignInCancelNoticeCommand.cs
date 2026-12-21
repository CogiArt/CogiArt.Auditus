// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// The owner confirms the notice of what the sign-in of this session cancelled (F47); it is deleted and not shown again.
/// </summary>
/// <param name="SessionId">The session of the request; only its own notice is touched</param>
public sealed record AcknowledgeSignInCancelNoticeCommand(Guid SessionId) : IRequest<int>;
