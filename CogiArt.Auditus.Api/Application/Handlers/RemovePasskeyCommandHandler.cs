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
/// Removes one passkey (the route needs a fresh sign-in) and, like every removal of a way in (login design §4.5), ends every other
/// signed-in session; the asking one stays. Removing the last passkey is allowed while the owner has the authenticator app (the UI warns);
/// an owner without it (the setup chose a passkey, owner decision 2026-12-07) keeps at least one trusted passkey, else the internet mode
/// would have no second way in (<see cref="PasskeyResult.LastWayIn"/>, checked before an announcement and again under the lock of the
/// owner row when the removal is done). While the own door is closed (<see cref="OwnDoor"/>) the app is no way in, so one trusted passkey
/// stays; while the sign-in is being moved to another app every passkey stays. Written to the sign-in log as
/// <see cref="SignInEventKind.PasskeyRemoved"/>. From a restricted session (recovery way) the removal of a known passkey is announced and
/// done only once released (<see cref="RecoveryRestrictionGate"/>).
/// </summary>
/// <param name="owners">Reads the owner row: whether it has the authenticator, and its credential version</param>
/// <param name="passkeys">Removes the passkey and revokes the other sessions</param>
/// <param name="time">The moment of the removal</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="gate">Announces the change instead when the session is restricted to the recovery way</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class RemovePasskeyCommandHandler(
    IOwnerAccountRepository owners,
    IOwnerPasskeyRepository passkeys,
    TimeProvider time,
    SignInEventRecorder events,
    RecoveryRestrictionGate gate,
    ILogger<RemovePasskeyCommandHandler> logger) : IRequestHandler<RemovePasskeyCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(RemovePasskeyCommand request, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new PasskeyOutcome(PasskeyResult.SessionEnded);
        }

        if (OwnDoor.IsMoving(owner))
        {
            logger.LogWarning("Passkey removal refused: the sign-in is being moved to another app");
            return new PasskeyOutcome(PasskeyResult.MoveRunning);
        }

        var stored = await passkeys.ListAsync(cancellationToken);
        if (!stored.Any(passkey => passkey.Id == request.Id))
        {
            return new PasskeyOutcome(PasskeyResult.NotFound);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!OwnDoor.AppIsWayIn(owner) && !stored.Any(passkey => passkey.Id != request.Id && passkey.IsTrustedAt(now)))
        {
            logger.LogWarning("Passkey removal refused: it is the last way in besides the password");
            return new PasskeyOutcome(PasskeyResult.LastWayIn);
        }

        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.PasskeyRemoved, request.Id, request.SessionId, request.Device, OwnerAuthMethod.Passkey);
        if (await gate.PassOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new PasskeyOutcome(PasskeyResult.Announced, EffectiveUtc: effectiveUtc);
        }

        var removal = await passkeys.RemoveAsync(request.Id, now, request.SessionId, owner.CredentialVersion, cancellationToken);
        if (removal != PasskeyRemoval.Removed)
        {
            return new PasskeyOutcome(removal switch
            {
                PasskeyRemoval.LastWayIn => PasskeyResult.LastWayIn,
                PasskeyRemoval.SessionEnded => PasskeyResult.SessionEnded,
                PasskeyRemoval.MoveRunning => PasskeyResult.MoveRunning,
                _ => PasskeyResult.NotFound,
            });
        }

        logger.LogInformation("Passkey removed");
        await events.RecordAsync(
            SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(PasskeyResult.Done);
    }
}
