// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Signs the owner out on every device, this one included: revokes every session on the server.
/// </summary>
/// <param name="CurrentSessionId">The session of the request, for the sign-in log</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record SignOutEverywhereCommand(Guid? CurrentSessionId, SignInDevice Device) : IRequest;
