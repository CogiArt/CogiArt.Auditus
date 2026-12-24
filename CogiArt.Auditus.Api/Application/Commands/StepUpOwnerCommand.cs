// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Renews the freshness of the session of the request after checking the password and, when the owner has one, the authenticator
/// code. A class, not a record, so that no generated ToString can print the password or the code.
/// </summary>
/// <param name="password">The owner password</param>
/// <param name="totpCode">The authenticator code; needed when the owner has an authenticator</param>
/// <param name="sessionId">The session of the request</param>
/// <param name="sessionAuthMethod">How the session was opened; a derived session is refused</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
public sealed class StepUpOwnerCommand(string password, string? totpCode, Guid sessionId, OwnerAuthMethod sessionAuthMethod, SignInDevice device)
    : IRequest<SecondFactorOutcome>
{
    public string Password { get; } = password;

    public string? TotpCode { get; } = totpCode;

    public Guid SessionId { get; } = sessionId;

    public OwnerAuthMethod SessionAuthMethod { get; } = sessionAuthMethod;

    public SignInDevice Device { get; } = device;
}