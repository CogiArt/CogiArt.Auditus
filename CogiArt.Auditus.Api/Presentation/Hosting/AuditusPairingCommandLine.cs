// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Root's pairing commands of the library (<see cref="KcPairingCommandLine"/>) with the rules of Auditus: an installation in a
/// local network is not paired with another app, because it maps no route of the shared sign-in; nothing is paired while the sign-in is
/// being moved; and a standing connection is never replaced, only one that the other app has ended or that
/// <c>--forget-same-server</c> gave up. A pairing that succeeded ends with the word <see cref="LinkedWord"/> on standard output.
/// On a server these commands are called only through <c>auditus-owner</c>, never the program directly: the script holds the lock of
/// the server scripts.
/// </summary>
public static class AuditusPairingCommandLine
{
    public const int RefusedExitCode = 7;
    public const string LinkedWord = "link-to-house=done";

    private const string MovingMessage =
        "Refused: a move of the sign-in is running; finish or abort it first. Nothing was changed.";

    private const string ConnectedMessage =
        "Refused: this app is connected to another app already, and that connection is not known to be ended. End it there, or run "
        + KcPairingCommandLine.ForgetSameServerSwitch + " first. Nothing was changed.";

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

        var links = args[0] == KcPairingCommandLine.LinkSwitch && args.Length == 1;
        if (links)
        {
            try
            {
                if (await LinkRefusalAsync(services, CancellationToken.None) is { } refusal)
                {
                    await error.WriteLineAsync(refusal);
                    return RefusedExitCode;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await error.WriteLineAsync($"The command failed ({exception.GetType().Name}); nothing was changed.");
                return KcPairingCommandLine.FailedExitCode;
            }
        }

        var exitCode = await KcPairingCommandLine.RunAsync(services, args, input, output, error);
        if (links && exitCode == KcPairingCommandLine.SucceededExitCode)
        {
            await output.WriteLineAsync(LinkedWord);
        }

        return exitCode;
    }

    private static async Task<string?> LinkRefusalAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuditusDbContext>().Database;
        // The library answers for an older database itself.
        if ((await database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return null;
        }

        var owner = await scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(cancellationToken);
        if (owner is not null && OwnDoor.IsMoving(owner))
        {
            return MovingMessage;
        }

        var pairing = scope.ServiceProvider.GetRequiredService<AppLinkPairingService>();
        return await pairing.IsPairedAsync(cancellationToken)
            && await pairing.AskNowAsync(cancellationToken) != AppLinkHouseAnswer.Ended
            ? ConnectedMessage
            : null;
    }
}
