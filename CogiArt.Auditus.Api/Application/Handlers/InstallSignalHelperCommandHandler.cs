// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Installs the newest checked Signal helper and, after a new one was put in place, lets every Signal account use it (a running
/// helper is restarted at the next tick).
/// </summary>
/// <param name="installer">Downloads, checks and puts the helper in place</param>
/// <param name="helpers">The supervisor of the linked-device helpers</param>
public sealed class InstallSignalHelperCommandHandler(ISignalHelperInstaller installer, ILinkedDeviceHelpers helpers)
    : IRequestHandler<InstallSignalHelperCommand, SignalHelperInstallOutcome>
{
    public async Task<SignalHelperInstallOutcome> Handle(InstallSignalHelperCommand request, CancellationToken cancellationToken)
    {
        var outcome = await installer.InstallAsync(cancellationToken);
        if (outcome == SignalHelperInstallOutcome.Installed)
        {
            helpers.UseNewBinary(HelperNetwork.Signal);
        }

        return outcome;
    }
}
