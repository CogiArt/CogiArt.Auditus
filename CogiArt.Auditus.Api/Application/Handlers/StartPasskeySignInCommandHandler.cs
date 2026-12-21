// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Starts a passkey sign-in without a user name: the options name no passkey (the authenticator offers the owner's discoverable
/// passkey), so they tell a stranger nothing about which passkeys exist. Without an owner there is nothing to sign in to.
/// </summary>
/// <param name="owners">Reads whether an owner exists</param>
/// <param name="starter">Starts the ceremony</param>
public sealed class StartPasskeySignInCommandHandler(IOwnerAccountRepository owners, PasskeyCeremonyStarter starter)
    : IRequestHandler<StartPasskeySignInCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(StartPasskeySignInCommand request, CancellationToken cancellationToken) =>
        await owners.FindAsync(cancellationToken) is null
            ? new PasskeyOutcome(PasskeyResult.SetupRequired)
            : new PasskeyOutcome(PasskeyResult.Done, Ceremony: starter.StartAssertion(PasskeyCeremonyPurpose.SignIn, null, []));
}
