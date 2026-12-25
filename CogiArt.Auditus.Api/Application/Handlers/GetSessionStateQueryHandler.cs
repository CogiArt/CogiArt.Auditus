// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Tells the sign-in page whether the first-start setup is still open, and whether the caller is signed in. Only for a signed-in
/// session it reads whether a profile picture is stored and names its version (its time in Unix milliseconds); any other answer
/// never reads the picture and always says none. While the setup is open and needs the one-time code (the internet mode, or the local
/// mode of the Windows installation) it says so and where the code comes from (the server command or the Start menu), and replaces that
/// code first when it is older than the maximum age (the server command that shows the setup link
/// asks this state before it reads the code file, so it always shows a current code). It says whether the sign-in (or the open setup) needs the second factor, which the page must ask for together with the
/// password; that reveals only whether an authenticator is set up, never anything about the password.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="pictures">Reads the time of the stored profile picture</param>
/// <param name="setupCode">Tells whether the setup needs the one-time code and renews an expired one</param>
/// <param name="deployment">The deployment mode: the internet mode always needs the second factor</param>
public sealed class GetSessionStateQueryHandler(
    IOwnerAccountRepository repository, IProfilePictureRepository pictures, ISetupCodeGate setupCode, IOptions<DeploymentOptions> deployment)
    : IRequestHandler<GetSessionStateQuery, SessionStateResponse>
{
    public async Task<SessionStateResponse> Handle(GetSessionStateQuery request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        var state = owner is null ? SessionState.SetupRequired : request.IsAuthenticated ? SessionState.SignedIn : SessionState.SignedOut;
        if (state == SessionState.SetupRequired)
        {
            setupCode.RenewIfExpired();
        }

        var pictureSaved = state == SessionState.SignedIn ? await pictures.FindUpdatedUtcAsync(cancellationToken) : null;
        return new SessionStateResponse(
            state,
            OwnerPasswordRules.MinLength,
            OwnerPasswordRules.MaxLength,
            pictureSaved is not null,
            pictureSaved is { } saved ? new DateTimeOffset(DateTime.SpecifyKind(saved, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : null,
            state == SessionState.SetupRequired && setupCode.IsRequired,
            state != SessionState.SignedIn && (deployment.Value.IsInternet || owner?.HasTotp == true),
            deployment.Value.IsInternet,
            state == SessionState.SetupRequired ? setupCode.Source : null,
            owner?.OwnDoorMark == OwnDoorMarks.AtHouse,
            state == SessionState.SignedIn && request.IsDerivedSession,
            state == SessionState.SignedIn ? request.SignedInVia : null);
    }
}
