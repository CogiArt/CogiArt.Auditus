// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts the registration of a new passkey by a signed-in session with a fresh sign-in: options for a discoverable credential, kept for
/// one answer of this session.
/// </summary>
/// <param name="SessionId">The session of the request</param>
public sealed record StartPasskeyRegistrationCommand(Guid SessionId) : IRequest<PasskeyOutcome>;
