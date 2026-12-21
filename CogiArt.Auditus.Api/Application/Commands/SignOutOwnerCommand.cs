// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Signs this device out: revokes the session of the request on the server, so a copy of its cookie stops working too. Other devices
/// stay signed in.
/// </summary>
/// <param name="SessionId">The session of the request</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record SignOutOwnerCommand(Guid SessionId, SignInDevice Device) : IRequest;
