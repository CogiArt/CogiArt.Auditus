// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// The owner's deliberate click after the sign-in halt: allows exactly one more connection test of the mailbox. Nothing is released
/// for an unknown account or for a mailbox that is not halted. The log names no mailbox.
/// </summary>
/// <param name="repository">Finds the account</param>
/// <param name="halts">Holds the sign-in halt per mailbox</param>
/// <param name="logger">Receives the fact of a release only</param>
public sealed class ReleaseSignInHaltCommandHandler(
    ISourceAccountRepository repository, SignInHaltLedger halts, ILogger<ReleaseSignInHaltCommandHandler> logger)
    : IRequestHandler<ReleaseSignInHaltCommand, ReleaseSignInHaltResult>
{
    public async Task<ReleaseSignInHaltResult> Handle(ReleaseSignInHaltCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return ReleaseSignInHaltResult.UnknownAccount;
        }

        if (!halts.Release(SignInHaltLedger.KeyOf(account.UserName, account.Host)))
        {
            return ReleaseSignInHaltResult.NotHalted;
        }

        logger.LogInformation("The owner released one more sign-in try after the halt");
        return ReleaseSignInHaltResult.Released;
    }
}
