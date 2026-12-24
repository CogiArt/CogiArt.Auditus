// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The part of the start that needs the database and concerns the owner, run once after the migration. Whenever the first setup needs the
/// one-time setup code (the internet mode, and the local mode of the Windows installation with <c>RequireSetupCode</c>): while no owner
/// exists it issues the code (a code still in its file is kept, so the setup link survives the restart); when an owner exists it retires a
/// code file that was left over (a delete that failed after the setup, a restored copy). In the internet mode only, an owner with neither a
/// confirmed authenticator nor a passkey stops the start (login design §10.1: the internet mode never signs in on the password alone, so a
/// second way in must exist; since the owner decision 2026-12-07 the setup sets up either the authenticator app or a passkey). Such an
/// owner comes from the local mode: set up the authenticator there first, or reset the owner and set up again. An owner row whose own door
/// is closed (<see cref="OwnDoor"/>) does not stop the start. The local mode without <c>RequireSetupCode</c> does nothing here.
/// </summary>
/// <param name="owners">Reads whether an owner exists</param>
/// <param name="passkeys">Reads whether the owner has a passkey</param>
/// <param name="setupCode">Issues the setup code, or retires a left-over one</param>
/// <param name="options">The section <c>Auditus:Deployment</c></param>
public sealed class OwnerStartup(
    IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, ISetupCodeGate setupCode, IOptions<DeploymentOptions> options)
{
    public const string OwnerWithoutSecondFactorProblem =
        "The internet mode needs an authenticator or a passkey for the existing owner, and neither is set up. Set up the authenticator in the local mode first, or reset the owner and set up again with the setup link.";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!setupCode.IsRequired)
        {
            return;
        }

        var owner = await owners.FindAsync(cancellationToken);
        if (OwnDoor.AllowsSetup(owner))
        {
            setupCode.Issue();
            return;
        }

        setupCode.Retire();

        if (options.Value.IsInternet && OwnDoor.IsOpen(owner) && !owner.HasTotp && (await passkeys.ListAsync(cancellationToken)).Count == 0)
        {
            throw new InvalidOperationException(OwnerWithoutSecondFactorProblem);
        }
    }
}
