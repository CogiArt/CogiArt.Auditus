// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes the authenticator and the recovery codes (local mode only) after checking a current code. A class, not a record, so that no
/// generated ToString can print the code.
/// </summary>
/// <param name="code">The code the app shows</param>
/// <param name="sessionId">The session of the request</param>
/// <param name="sessionAuthMethod">How the session was opened; a derived session is refused</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
/// <param name="recoveryRestricted">Whether the session is restricted to the recovery way: the change is then announced and done only
/// once released</param>
public sealed class DisableTotpCommand(string code, Guid sessionId, OwnerAuthMethod sessionAuthMethod, SignInDevice device, bool recoveryRestricted)
    : IRequest<SecondFactorOutcome>
{
    public string Code { get; } = code;

    public Guid SessionId { get; } = sessionId;

    public OwnerAuthMethod SessionAuthMethod { get; } = sessionAuthMethod;

    public SignInDevice Device { get; } = device;

    public bool RecoveryRestricted { get; } = recoveryRestricted;
}