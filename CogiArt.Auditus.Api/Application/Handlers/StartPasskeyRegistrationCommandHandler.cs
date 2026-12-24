// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Starts the registration of a new passkey for a signed-in session (the route needs a fresh sign-in): the options exclude the owner's
/// passkeys, so an authenticator that holds one already is not registered twice. At <see cref="PasskeyDefaults.MaxPasskeys"/> passkeys
/// no new one starts, and none while the sign-in is being moved to another app (<see cref="OwnDoor.IsMoving"/>).
/// </summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="passkeys">Reads the owner's passkeys</param>
/// <param name="starter">Starts the ceremony</param>
public sealed class StartPasskeyRegistrationCommandHandler(
    IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, PasskeyCeremonyStarter starter)
    : IRequestHandler<StartPasskeyRegistrationCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(StartPasskeyRegistrationCommand request, CancellationToken cancellationToken)
    {
        if (await owners.FindAsync(cancellationToken) is { } owner && OwnDoor.IsMoving(owner))
        {
            return new PasskeyOutcome(PasskeyResult.MoveRunning);
        }

        var stored = await passkeys.ListAsync(cancellationToken);
        if (stored.Count >= PasskeyDefaults.MaxPasskeys)
        {
            return new PasskeyOutcome(PasskeyResult.LimitReached);
        }

        var ceremony = starter.StartRegistration(request.SessionId, stored.Select(passkey => passkey.CredentialId).ToList());
        return new PasskeyOutcome(PasskeyResult.Done, Ceremony: ceremony);
    }
}
