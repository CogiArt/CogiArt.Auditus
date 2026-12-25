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
/// Starts the passkey step-up of a signed-in session: the options allow exactly the owner's passkeys and the ceremony answers only this
/// session. Without a passkey there is nothing to start, and none starts while the sign-in is being moved to another app
/// (<see cref="OwnDoor.IsMoving"/>).
/// </summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="passkeys">Reads the owner's passkeys</param>
/// <param name="starter">Starts the ceremony</param>
public sealed class StartPasskeyStepUpCommandHandler(
    IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, PasskeyCeremonyStarter starter)
    : IRequestHandler<StartPasskeyStepUpCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(StartPasskeyStepUpCommand request, CancellationToken cancellationToken)
    {
        if (await owners.FindAsync(cancellationToken) is { } owner && OwnDoor.IsMoving(owner))
        {
            return new PasskeyOutcome(PasskeyResult.MoveRunning);
        }

        var stored = await passkeys.ListAsync(cancellationToken);
        if (stored.Count == 0)
        {
            return new PasskeyOutcome(PasskeyResult.NotFound);
        }

        var ceremony = starter.StartAssertion(
            PasskeyCeremonyPurpose.StepUp, request.SessionId, stored.Select(passkey => passkey.CredentialId).ToList());
        return new PasskeyOutcome(PasskeyResult.Done, Ceremony: ceremony);
    }
}
