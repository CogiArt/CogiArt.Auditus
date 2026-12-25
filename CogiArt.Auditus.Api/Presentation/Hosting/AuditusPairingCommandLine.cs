// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Root's pairing commands of the library (<see cref="KcPairingCommandLine"/>) with the one rule of Auditus: an installation in a
/// local network is not paired with another app, because it maps no route of the shared sign-in.
/// </summary>
public static class AuditusPairingCommandLine
{
    private const string LocalNetworkMessage =
        "An installation in a local network is not paired with another app; nothing was changed.";

    /// <param name="services">The built host's services</param>
    /// <param name="args">The command line arguments, the pairing switch first</param>
    /// <param name="input">Supplies the pairing code</param>
    /// <param name="output">Receives the pairing code of an offer</param>
    /// <param name="error">Receives the outcome</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        var hosting = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting;
        if (hosting.AllowLanAccess && args[0] is KcPairingCommandLine.OfferSwitch or KcPairingCommandLine.LinkSwitch)
        {
            await error.WriteLineAsync(LocalNetworkMessage);
            return KcPairingCommandLine.NoSuchSideExitCode;
        }

        return await KcPairingCommandLine.RunAsync(services, args, input, output, error);
    }
}
