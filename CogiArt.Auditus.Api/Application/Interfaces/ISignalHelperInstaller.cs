// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Installs the newest Signal helper Auditus may run and can check (a newer signed release, else the one of the built-in pin) from its GitHub release, one install at a time.
/// </summary>
public interface ISignalHelperInstaller
{
    Task<SignalHelperInstallOutcome> InstallAsync(CancellationToken cancellationToken);
}
