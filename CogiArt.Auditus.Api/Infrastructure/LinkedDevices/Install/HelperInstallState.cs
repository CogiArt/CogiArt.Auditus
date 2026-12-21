// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Whether Auditus can install the helper of a network itself.
/// </summary>
/// <param name="Installable">The helper is not usable, no own path is configured and a build exists for this machine</param>
/// <param name="UpdateAvailable">An older release Auditus installed is there; installing replaces it</param>
public sealed record HelperInstallState(bool Installable, bool UpdateAvailable)
{
    public static readonly HelperInstallState None = new(false, false);
}
