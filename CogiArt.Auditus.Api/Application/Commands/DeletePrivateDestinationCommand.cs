// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes one approved private destination; connections to it are refused again.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record DeletePrivateDestinationCommand(Guid Id, SignInDevice Device, Guid? SessionId)
    : IRequest<PrivateDestinationWriteResult>;
