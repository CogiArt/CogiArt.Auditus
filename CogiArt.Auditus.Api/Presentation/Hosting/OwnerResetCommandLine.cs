// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Security;
using Npgsql;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The reset of every way in from the server's command line (login design §7.1, the Linux counterpart of <c>reset-password.ps1</c>):
/// <c>CogiArt.Auditus.Api --reset-owner</c> only tells whether an owner exists, <c>--reset-owner --confirm</c> runs <see cref="OwnerReset"/>,
/// <c>--reset-owner --confirm --clear-recipient</c> removes the notification recipient as well. Both say which settings a reset keeps and
/// should be checked (recipient, AI providers, accounts); the theme and the UI language go with the owner and come back from the browser
/// of the next sign-in.
/// It runs only when the first argument is exactly <see cref="ResetSwitch"/>; it reads the same configuration as the API (so the same
/// database), but never migrates, starts a background service or listens on a port. Access to the server is the proof of ownership.
/// While another app handles the sign-in (<see cref="OwnerReset.IsSignInAtHouseAsync"/>) it ends the accesses, paired browser extensions among them, and keeps the owner row;
/// with any other mark it says so and changes nothing (a confirmed run ends with the failure code). So it does beside a marker file
/// (<see cref="MoveMarkerReader"/>) with an empty mark: the next start would hand the sign-in over or refuse, so a new setup would be lost.
/// It first names the database and its host (never a password); nothing it prints names a password or a code. A confirmed reset first
/// deletes the setup code file (<see cref="SetupCodeFile.TryDelete"/>), so the next start makes a new code (internet mode, or the local mode of the Windows installation) and an older
/// setup link stops working; when the file cannot be deleted nothing is reset (fail-closed). It names that file.
/// </summary>
public static class OwnerResetCommandLine
{
    public const string ResetSwitch = "--reset-owner";
    public const string ConfirmSwitch = "--confirm";
    public const string ClearRecipientSwitch = "--clear-recipient";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;

    /// <summary>The last line of a confirmed reset that succeeded. The scripts require it besides the exit code, because a runner can
    /// report a terminated command as ended with 0.</summary>
    public const string DoneLine = "owner-reset=done";

    public const string SignInElsewhereNotice =
        "Sign-in for this installation is handled by another app or is being moved to it, so it cannot be reset here. Nothing was changed.";

    public const string MarkerNotice =
        "The marker file " + SignInAtHouseMarker.FilePath + " says that another app handles the sign-in, but the database does not. Nothing was changed. Take the sign-in back first: auditus-owner --move-back --confirm. It removes the owner and that file.";

    public const string AccessEndedNotice =
        "Password and authenticator are not reset here: the app that handles the sign-in resets them.";

    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";

    private const string KeptSettingsNotice =
        "A reset keeps every setting except the colour theme and the UI language, which the next sign-in takes over from the browser it is made in. After the new setup check what a stranger who was signed in may have changed: the notification recipient (Settings, Notifications), the AI providers and their addresses (Settings, AI), the accounts and the MCP settings. Connected apps were disconnected and every paired browser extension ended; after a takeover also replace the keys at the providers.";

    /// <summary>True only when the first argument is exactly <see cref="ResetSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], ResetSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ConfirmSwitch"/> is the second argument, right after the reset switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsConfirmed(string[] args) => args.Length > 1 && string.Equals(args[1], ConfirmSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ClearRecipientSwitch"/> comes right after the confirmation.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsClearRecipient(string[] args) =>
        IsConfirmed(args) && args.Length > 2 && string.Equals(args[2], ClearRecipientSwitch, StringComparison.Ordinal);

    /// <summary>The arguments the configuration reads: all after the reset switch, its confirmation and the recipient switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static string[] ConfigurationArguments(string[] args) =>
        args.Skip(IsClearRecipient(args) ? 3 : IsConfirmed(args) ? 2 : 1).ToArray();

    /// <param name="args">The command line arguments, the reset switch first</param>
    /// <returns>The exit code of the process</returns>
    public static Task<int> RunAsync(string[] args) => RunAsync(args, MoveMarkerReader.PathOfThisPlatform());

    /// <param name="args">The command line arguments, the reset switch first</param>
    /// <param name="markerPath">The marker file; null where this platform has none</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args, string? markerPath)
    {
        var exitCode = await ResetAsync(args, markerPath);
        if (exitCode == SucceededExitCode && IsConfirmed(args))
        {
            Console.WriteLine(DoneLine);
        }

        return exitCode;
    }

    private static async Task<int> ResetAsync(string[] args, string? markerPath)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ConfigurationArguments(args) });
        builder.Configuration.AddAuditusSecretFiles();
        builder.Logging.AddFilter(EntityFrameworkCategory, LogLevel.Warning);
        builder.Services.AddAuditusDatabase(builder.Configuration);
        builder.Services.AddScoped<OwnerReset>();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            Console.WriteLine($"Database: {DatabaseName(builder.Configuration)}");
            var reset = scope.ServiceProvider.GetRequiredService<OwnerReset>();
            if (await reset.IsRefusedAsync(CancellationToken.None))
            {
                return Refuse(SignInElsewhereNotice, IsConfirmed(args));
            }

            var atHouse = await reset.IsSignInAtHouseAsync(CancellationToken.None);
            if (!atHouse && MoveMarkerReader.Read(markerPath).State != MoveMarkerState.Absent)
            {
                return Refuse(MarkerNotice, IsConfirmed(args));
            }

            if (!IsConfirmed(args) && atHouse)
            {
                Console.WriteLine($"An owner exists and another app handles the sign-in. Run again with {ConfirmSwitch} to end every session, passkey, MCP token, announced change, app connection and paired browser extension, and to lift every lock; add {ClearRecipientSwitch} after it to remove the notification recipient (bot and chat) as well.");
                Console.WriteLine(AccessEndedNotice);
                return SucceededExitCode;
            }

            if (!IsConfirmed(args))
            {
                var exists = await reset.OwnerExistsAsync(CancellationToken.None);
                Console.WriteLine(exists
                    ? $"An owner exists. Run again with {ConfirmSwitch} to remove the password, the authenticator, the recovery codes, the passkeys, every session and paired browser extension, and to lift every lock; add {ClearRecipientSwitch} after it to remove the notification recipient (bot and chat) as well."
                    : "No owner exists; the next start asks for the setup.");
                Console.WriteLine(KeptSettingsNotice);
                return SucceededExitCode;
            }

            var codeFile = SetupCodePath(builder.Configuration);
            if (!SetupCodeFile.TryDelete(codeFile))
            {
                Console.Error.WriteLine($"The old setup code file could not be deleted, so nothing was reset; delete it by hand and run the reset again: {codeFile}");
                return FailedExitCode;
            }

            var clearRecipient = IsClearRecipient(args);
            var outcome = await reset.ResetAsync(TimeProvider.System.GetUtcNow().UtcDateTime, clearRecipient, CancellationToken.None);
            if (outcome == OwnerResetOutcome.Refused)
            {
                return Refuse(SignInElsewhereNotice, confirmed: true);
            }

            var kept = outcome == OwnerResetOutcome.AccessEnded;
            Console.WriteLine(outcome switch
            {
                OwnerResetOutcome.Removed => "The owner was removed, every paired browser extension ended and every lock lifted.",
                OwnerResetOutcome.AccessEnded => "Every session, passkey, MCP token, announced change, app connection and paired browser extension ended and every lock was lifted.",
                _ => "No owner existed; every lock was lifted.",
            });
            Console.WriteLine(clearRecipient
                ? "The notification recipient was removed; pair your own bot and chat again after the setup."
                : $"The notification recipient was kept ({ClearRecipientSwitch} removes it).");
            if (kept)
            {
                Console.WriteLine(AccessEndedNotice);
                return SucceededExitCode;
            }

            Console.WriteLine(KeptSettingsNotice);
            Console.WriteLine($"Restart Auditus now. Where a setup code is needed (internet mode, Windows installation) the start writes a new one to {codeFile}; on a Linux server `sudo {SetupCodeRules.LinkCommand}` then shows the setup link, on Windows open Auditus from the Start menu.");
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Console.Error.WriteLine($"The reset failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    private static int Refuse(string notice, bool confirmed)
    {
        (confirmed ? Console.Error : Console.Out).WriteLine(notice);
        return confirmed ? FailedExitCode : SucceededExitCode;
    }

    private static string DatabaseName(IConfiguration configuration)
    {
        var connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString(AuditusDatabaseSetup.ConnectionStringName));
        return $"{connection.Database} on {connection.Host}";
    }

    internal static string SetupCodePath(IConfiguration configuration) =>
        (configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions())
            .ResolveSetupCodePath(DataProtectionSetup.ResolveKeyRingPath(configuration[DataProtectionSetup.KeyRingPathKey]));
}
