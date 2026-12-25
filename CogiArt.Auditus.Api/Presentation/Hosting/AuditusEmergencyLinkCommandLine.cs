// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Root's <c>--emergency-link</c> of the library, the only switch of its owner command line Auditus takes (the reset is Auditus' own,
/// <see cref="OwnerResetCommandLine"/>). An installation in a local network creates no link, because it maps no route that would take it.
/// </summary>
public static class AuditusEmergencyLinkCommandLine
{
    private const string LocalNetworkMessage =
        "An installation in a local network has no sign-in at another app and gives no emergency link; nothing was changed.";

    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && args[0] == KcOwnerCommandLine.EmergencyLinkSwitch;

    /// <param name="services">The built host's services</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="output">Receives the link</param>
    /// <param name="error">Receives the outcome</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        if (services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.AllowLanAccess)
        {
            await error.WriteLineAsync(LocalNetworkMessage);
            return KcOwnerCommandLine.NoSuchSideExitCode;
        }

        return await KcOwnerCommandLine.RunAsync(services, args, output, error);
    }
}
