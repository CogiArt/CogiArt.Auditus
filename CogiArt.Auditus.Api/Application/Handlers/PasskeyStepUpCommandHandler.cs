// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// The step-up of a signed-in session with a passkey (login design §4.1, §5): <see cref="PasskeyAssertionCheck"/> checks the answer of
/// a ceremony this session started, under the brake of the passkey way (never the step-up counter of the session, so wrong
/// authenticator codes do not block it). On success the session's freshness and its passkey proof are renewed; the session id and the
/// cookie stay. The sign-in method of the session does not change. A passkey still in its wait (added in a restricted session) steps
/// up only a restricted session, which it cannot lift out of the restriction; an unrestricted session refuses it, so such a passkey never
/// renews the proof that cancels the recovery way or lifts the locks. While the sign-in is being moved to another app
/// (<see cref="OwnDoor.IsMoving"/>) every attempt is refused before anything is counted or checked, so no fresh session creates an
/// access meanwhile. A restricted derived session (opened after an emergency way at the other app) is never confirmed: such a session
/// never becomes fresh.
/// </summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="check">Checks the answer</param>
/// <param name="sessions">Renews the freshness of the session</param>
/// <param name="time">The moment of the step-up</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class PasskeyStepUpCommandHandler(
    IOwnerAccountRepository owners,
    PasskeyAssertionCheck check,
    IOwnerSessionRepository sessions,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<PasskeyStepUpCommandHandler> logger) : IRequestHandler<PasskeyStepUpCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(PasskeyStepUpCommand request, CancellationToken cancellationToken)
    {
        if (await owners.FindAsync(cancellationToken) is { } owner && OwnDoor.IsMoving(owner))
        {
            logger.LogWarning("Step-up by passkey refused: the sign-in is being moved to another app");
            return new PasskeyOutcome(PasskeyResult.MoveRunning);
        }

        var (passkey, refusal) = await check.CheckAsync(
            request.CeremonyId,
            PasskeyCeremonyPurpose.StepUp,
            request.SessionId,
            request.Assertion,
            SignInEventKind.StepUp,
            request.Device,
            cancellationToken);
        if (passkey is null)
        {
            return refusal!;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!request.RecoveryRestricted && !passkey.IsTrustedAt(now))
        {
            logger.LogWarning("Step-up refused: a passkey still in its wait cannot confirm an unrestricted session");
            await events.RecordAsync(
                SignInEventKind.StepUp, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
            return new PasskeyOutcome(PasskeyResult.Refused);
        }

        if (request is { RecoveryRestricted: true, SessionAuthMethod: OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink })
        {
            logger.LogWarning("Step-up refused: a restricted session of the other app is never confirmed");
            await events.RecordAsync(
                SignInEventKind.StepUp, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
            return new PasskeyOutcome(PasskeyResult.Refused);
        }

        if (!await sessions.RenewAuthenticationAsync(request.SessionId, now, true, cancellationToken))
        {
            return new PasskeyOutcome(PasskeyResult.SetupRequired);
        }

        logger.LogInformation("Step-up done ({Method})", OwnerAuthMethod.Passkey);
        await events.RecordAsync(
            SignInEventKind.StepUp, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(PasskeyResult.Done);
    }
}
