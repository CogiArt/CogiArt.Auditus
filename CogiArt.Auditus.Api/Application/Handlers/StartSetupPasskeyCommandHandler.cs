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
/// The passkey step of the first setup in the internet mode (owner decision 2026-12-07: passkey or authenticator app): only while no owner
/// exists and only with the right one-time setup code (checked and counted by the setup code gate like the authenticator step; a wrong
/// code is written to the sign-in log), a registration ceremony starts in the one setup slot of the ceremony store, bound to this browser
/// by the HttpOnly ceremony cookie. A new start replaces the waiting one. Nothing is stored in the database: the setup itself stores the
/// owner and the passkey together. The local mode has no such step, also with the setup code of the Windows installation.
/// </summary>
/// <param name="repository">Reads whether an owner exists</param>
/// <param name="setupCode">Checks the setup code</param>
/// <param name="deployment">The deployment mode: the step exists in the internet mode only</param>
/// <param name="starter">Starts the ceremony</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class StartSetupPasskeyCommandHandler(
    IOwnerAccountRepository repository,
    ISetupCodeGate setupCode,
    IOptions<DeploymentOptions> deployment,
    PasskeyCeremonyStarter starter,
    SignInEventRecorder events) : IRequestHandler<StartSetupPasskeyCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StartSetupPasskeyCommand request, CancellationToken cancellationToken)
    {
        if (!deployment.Value.IsInternet)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        if (!OwnDoor.AllowsSetup(await repository.FindAsync(cancellationToken)))
        {
            return new SecondFactorOutcome(SecondFactorResult.AlreadyExists);
        }

        var verdict = setupCode.Verify(request.SetupCode);
        if (verdict.Result == SetupCodeCheck.Blocked)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeBlocked, verdict.RetryAfter);
        }

        if (verdict.Result != SetupCodeCheck.Accepted)
        {
            await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Failed, null, request.Device, null);
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeRefused);
        }

        return new SecondFactorOutcome(SecondFactorResult.Done, Ceremony: starter.StartSetupRegistration());
    }
}
