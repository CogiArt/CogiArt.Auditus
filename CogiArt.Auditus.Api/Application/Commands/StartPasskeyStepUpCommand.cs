// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts the step-up of a signed-in session with a passkey: options that allow the owner's passkeys, kept for one answer of this
/// session.
/// </summary>
/// <param name="SessionId">The session of the request</param>
public sealed record StartPasskeyStepUpCommand(Guid SessionId) : IRequest<PasskeyOutcome>;
