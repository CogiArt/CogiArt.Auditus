// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// The step-up of a signed-in session (login design §4.1, §4.3): the password and, when the owner has an authenticator, its code are
/// checked by <see cref="StepUpCodeCheck"/> under the brake of this session, and on success only the session's
/// <c>authenticated_utc</c> is renewed; the session id and the cookie stay, so other tabs on the same cookie go on working. The internet
/// mode never accepts the password alone. A recovery code is not a step-up. Every attempt is written to the sign-in log.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="hasher">Checks the password</param>
/// <param name="check">Checks the code under the step-up brake</param>
/// <param name="sessions">Renews the freshness of the session</param>
/// <param name="time">The moment of the step-up</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class StepUpOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    StepUpCodeCheck check,
    IOwnerSessionRepository sessions,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
    ILogger<StepUpOwnerCommandHandler> logger) : IRequestHandler<StepUpOwnerCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StepUpOwnerCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        if (!OwnDoor.IsOpen(owner, request.SessionAuthMethod))
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        var needsCode = owner.HasTotp || deployment.Value.IsInternet;
        if (needsCode && request.TotpCode is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var attempt = new StepUpCodeAttempt(
            request.SessionId,
            request.Device,
            SignInEventKind.StepUp,
            request.TotpCode,
            needsCode,
            () => hasher.Verify(owner.PasswordHash, request.Password) != OwnerPasswordCheck.Wrong);
        if (await check.CheckAsync(owner, attempt, now, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (!await sessions.RenewAuthenticationAsync(request.SessionId, now, false, cancellationToken))
        {
            return await repository.FindAsync(cancellationToken) is { } current && !OwnDoor.IsOpen(current)
                ? new SecondFactorOutcome(SecondFactorResult.NotPossible)
                : new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        logger.LogInformation("Step-up done");
        await events.RecordAsync(
            SignInEventKind.StepUp, SignInEventOutcome.Succeeded, StepUpCodeCheck.MethodOf(attempt), request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}