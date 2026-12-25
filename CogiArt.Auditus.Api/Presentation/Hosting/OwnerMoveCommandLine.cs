// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The commands that move the sign-in to another app and back (<see cref="IOwnerMove"/>), called on a Linux server by
/// <c>deploy/auditus-owner</c>. Standard output carries only the words a script reads, after the change is stored; refusals and failures go
/// to standard error, and a failure names only its type. The program log stays silent; a step that changed something is a row of the
/// sign-in log. The export writes the message only into a pipe and checks that before it reads any setting. Only the beginning, the commit
/// and the question to the other app load the connection and the key ring, so an abort and the way back work with a damaged key ring too.
/// No command migrates, listens on a port or starts a background service. Any argument that starts with <see cref="SwitchPrefix"/> counts
/// as a request, so a mistyped command never starts the web server. After the command only settings of the form <c>--name=value</c> are
/// accepted.
/// </summary>
public static class OwnerMoveCommandLine
{
    public const string SwitchPrefix = "--move-";
    public const string AskHouseSwitch = "--ask-house";
    public const string ConfirmSwitch = "--confirm";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int WrongCallExitCode = 2;
    public const int SecretClosedExitCode = 4;
    public const int RefusedExitCode = 7;
    public const int DatabaseOlderExitCode = 8;

    private const string StateSwitch = "--move-state";
    private const string BeginSwitch = "--move-begin";
    private const string ExportSwitch = "--move-export";
    private const string CommitSwitch = "--move-commit";
    private const string AbortSwitch = "--move-abort";
    private const string BackSwitch = "--move-back";
    private const string SettingPrefix = "--";
    private const char SettingSeparator = '=';

    private const string StateWord = "state=";
    private const string NumberWord = "handover=";
    private const string HouseLinkWord = "house-link=";
    private const string HouseAnswerWord = "house-answer=";
    private const string CommitDone = "move-commit=done";
    private const string AbortDone = "move-abort=done";
    private const string BackDone = "moved-back=done";

    private const string Usage =
        "Usage: --move-state [--ask-house] | --move-begin | --move-export | --move-commit <number> | --move-abort <number> | --move-back [--confirm]";

    private const string NoPipeMessage = "The export writes only into a pipe to the app that takes the sign-in over; nothing was read.";
    private const string DatabaseOlderMessage = "The database is older than this release; start Auditus once, then try again. Nothing was changed.";
    private const string UnknownMarkMessage = "The stored sign-in state is not known to this release.";
    private const string NoMoveRunningMessage = "No move of the sign-in is running; nothing was written.";
    private const string SecretClosedMessage = "The authenticator secret cannot be opened with the key ring of this installation; nothing was written.";
    private const string LimitMessage = "The stored sign-in data breaks a limit of the message; nothing was written.";
    private const string NoEmergencyLinkReason =
        "Refused: this release opens no session with an emergency link, so the owner could be locked out while the other app does not answer.";

    private const string NotConfirmedReason =
        "Refused: the app that is to handle the sign-in is not connected on this server or did not confirm the connection just now.";

    private const string RestartHandsOverNotice = "A restart of Auditus completes the move too, without asking the other app.";

    private const string RestartStaysClosedNotice = "A restart of Auditus completes the move once the installed release opens such a session; until then it starts with the sign-in closed.";

    private const string CommitRefusedMessage =
        "Refused: no move with this number is running, or the marker file is missing or names another number. Nothing was changed.";

    private const string AbortRefusedMessage =
        "Refused: the marker file exists, the sign-in is handed over already, or another move is running. Nothing was changed.";

    private const string LostNotice =
        "Taking the sign-in back removes the owner of this installation. Lost are the passkeys, the MCP tokens, the colour theme and the UI language, every session, and a password, an authenticator and recovery codes that are still stored here. The accounts, messages, notes and every other setting stay, and so do the connected apps. The connection to the app that handled the sign-in ends, so nobody signs in through it any more. Afterwards the setup asks for a new password; the old one is never valid again.";

    private const string ConfirmNotice = "Nothing was changed. To do it: auditus-owner --move-back --confirm";
    private const string DoneBeforeNotice = "The sign-in was taken back before; only the marker file was left. No new password is needed.";

    private const string DoneNotice =
        "The sign-in was taken back and the owner removed. Now: systemctl restart auditus-api. Then auditus-setup-link shows the setup link for a new password. The app that had the sign-in was not told: end its connection to Auditus there by hand. Before the sign-in is moved again, the owner of that app must be reset there and Auditus paired with it anew.";

    private const string NothingToTakeBackMessage = "Refused: the sign-in is not handed over and no move is running. Nothing was changed.";

    private const string MarkerUnreadableMessage =
        "Refused: the marker file " + SignInAtHouseMarker.FilePath + " cannot be read or holds no valid number, so nothing was changed. "
        + "Replace it as root with one that holds a fresh number, then run auditus-owner --move-back --confirm again; a start of Auditus in between keeps the sign-in closed:\n"
        + "f=" + SignInAtHouseMarker.FilePath
        + "; uuidgen | tr 'A-F' 'a-f' > \"$f.new\" && chown root:root \"$f.new\" && chmod 0644 \"$f.new\" && mv -fT \"$f.new\" \"$f\"";

    private static readonly string[] Switches = [StateSwitch, BeginSwitch, ExportSwitch, CommitSwitch, AbortSwitch, BackSwitch];

    /// <summary>True when any argument starts with <see cref="SwitchPrefix"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Any(IsMoveArgument);

    /// <param name="args">The command line arguments: the command, its own argument, then settings</param>
    /// <param name="surroundings">Standard output and error, the pipe check and the marker file</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args, OwnerMoveSurroundings surroundings)
    {
        var command = args[0];
        var option = args.Length > 1 && TakesOption(command, args[1]) ? args[1] : null;
        var settings = args.Skip(option is null ? 1 : 2).ToArray();
        var number = Guid.Empty;
        if (!Switches.Contains(command, StringComparer.Ordinal)
            || !settings.All(IsSetting)
            || (NeedsNumber(command) && !MoveNumber.TryParse(option, out number)))
        {
            return await EndAsync(surroundings.Error, Usage, WrongCallExitCode);
        }

        if (command == ExportSwitch && !surroundings.IsOutputPipe())
        {
            return await EndAsync(surroundings.Error, NoPipeMessage, WrongCallExitCode);
        }

        if (command == BackSwitch && option is null)
        {
            await surroundings.Output.WriteLineAsync(LostNotice);
            return await EndAsync(surroundings.Output, ConfirmNotice, WrongCallExitCode);
        }

        try
        {
            var asksHouse = command is BeginSwitch or CommitSwitch || option == AskHouseSwitch;
            await using var app = BuildHost(settings, withKeyRing: asksHouse || command == ExportSwitch, asksHouse);
            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var database = services.GetRequiredService<AuditusDbContext>().Database;
            if ((await database.GetPendingMigrationsAsync()).Any())
            {
                return await EndAsync(surroundings.Error, DatabaseOlderMessage, DatabaseOlderExitCode);
            }

            return command switch
            {
                StateSwitch => await StateAsync(services, option is not null, surroundings),
                BeginSwitch => await BeginAsync(services, surroundings),
                ExportSwitch => await ExportAsync(services, surroundings),
                CommitSwitch => await CommitAsync(services, number, surroundings),
                AbortSwitch => await AbortAsync(services, number, surroundings),
                _ => await TakeBackAsync(services, surroundings),
            };
        }
        catch (Exception exception)
        {
            return await EndAsync(
                surroundings.Error, $"The command failed ({exception.GetType().Name}). {StateSwitch} says where the sign-in stands.", FailedExitCode);
        }
    }

    private static bool IsMoveArgument(string argument) => argument.StartsWith(SwitchPrefix, StringComparison.Ordinal);

    private static bool NeedsNumber(string command) => command is CommitSwitch or AbortSwitch;

    private static bool TakesOption(string command, string argument) =>
        NeedsNumber(command)
        || (command == StateSwitch && argument == AskHouseSwitch)
        || (command == BackSwitch && argument == ConfirmSwitch);

    private static bool IsSetting(string argument) =>
        argument.StartsWith(SettingPrefix, StringComparison.Ordinal) && argument.Contains(SettingSeparator) && !IsMoveArgument(argument);

    private static async Task<int> StateAsync(IServiceProvider services, bool askHouse, OwnerMoveSurroundings surroundings)
    {
        var state = await services.GetRequiredService<IOwnerMove>().ReadStateAsync(CancellationToken.None);
        var word = state.Phase switch
        {
            OwnerMovePhase.None => "none",
            OwnerMovePhase.Running => "running",
            OwnerMovePhase.Moved => "moved",
            _ => null,
        };
        if (word is null)
        {
            return await EndAsync(surroundings.Error, UnknownMarkMessage, FailedExitCode);
        }

        var connection = askHouse ? await services.GetRequiredService<IHouseConnection>().AskAsync(CancellationToken.None) : null;
        await surroundings.Output.WriteLineAsync(StateWord + word);
        if (state.Number is { } number)
        {
            await surroundings.Output.WriteLineAsync(NumberWord + MoveNumber.Text(number));
        }

        if (connection is not null)
        {
            await surroundings.Output.WriteLineAsync(HouseLinkWord + (connection.IsPaired ? "paired" : "none"));
            await surroundings.Output.WriteLineAsync(HouseAnswerWord + AnswerWord(connection.Answer));
        }

        return SucceededExitCode;
    }

    private static string AnswerWord(HouseAnswer answer) => answer switch
    {
        HouseAnswer.Holds => "holds",
        HouseAnswer.Ended => "ended",
        HouseAnswer.Unreachable => "unreachable",
        _ => "none",
    };

    private static async Task<int> BeginAsync(IServiceProvider services, OwnerMoveSurroundings surroundings)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var deployment = configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions();
        var conditions = new OwnerMoveConditions(AuthenticatorRequired: deployment.IsInternet, MarkerPresent: IsMarkerPresent(surroundings));
        var beginning = await services.GetRequiredService<IOwnerMove>().BeginAsync(
            conditions, services.GetRequiredService<SignInHandOverCheck>(), Now(services), CancellationToken.None);
        return beginning.Number is { } number
            ? await EndAsync(surroundings.Output, NumberWord + MoveNumber.Text(number), SucceededExitCode)
            : await EndAsync(surroundings.Error, RefusalText(beginning.Refusal), RefusedExitCode);
    }

    private static string RefusalText(OwnerMoveRefusal? refusal) => refusal switch
    {
        OwnerMoveRefusal.NoOwner => "Refused: this installation has no owner yet; finish the setup first.",
        OwnerMoveRefusal.DoorClosed => "Refused: the sign-in is handled by another app already.",
        OwnerMoveRefusal.ChangeAnnounced => "Refused: a change of the sign-in is announced and still waiting; let it finish or withdraw it first.",
        OwnerMoveRefusal.PasskeyWaiting => "Refused: a new passkey is still in its waiting time; wait or remove it first.",
        OwnerMoveRefusal.RecoverySessionActive => "Refused: a session signed in with a recovery code is still open; finish the recovery or sign out first.",
        OwnerMoveRefusal.AuthenticatorMissing => "Refused: no authenticator app is set up; set one up in the settings first.",
        OwnerMoveRefusal.NoEmergencyLink => NoEmergencyLinkReason,
        OwnerMoveRefusal.NotConnected => NotConfirmedReason,
        OwnerMoveRefusal.EmergencyLinkOpen => "Refused: an emergency link is still open; end it with auditus-owner --emergency-link revoke-all first.",
        OwnerMoveRefusal.MarkerPresent => "Refused: the marker file of an earlier move still exists.",
        _ => "Refused.",
    };

    private static async Task<int> ExportAsync(IServiceProvider services, OwnerMoveSurroundings surroundings)
    {
        var move = await services.GetRequiredService<IOwnerMove>().ReadRunningAsync(CancellationToken.None);
        if (move is null)
        {
            return await EndAsync(surroundings.Error, NoMoveRunningMessage, RefusedExitCode);
        }

        string? secret;
        try
        {
            secret = move.Owner.HasTotp ? services.GetRequiredService<ISecretProtector>().Unprotect(move.Owner.ProtectedTotpSecret!) : null;
        }
        catch (Exception exception) when (exception is CryptographicException or InvalidOperationException)
        {
            return await EndAsync(surroundings.Error, SecretClosedMessage, SecretClosedExitCode);
        }

        if (OwnerHandoverMessage.Write(move, secret, Now(services)) is not { } message)
        {
            return await EndAsync(surroundings.Error, LimitMessage, FailedExitCode);
        }

        await using var output = surroundings.OpenOutput();
        await output.WriteAsync(message);
        await output.FlushAsync();
        return SucceededExitCode;
    }

    private static async Task<int> CommitAsync(IServiceProvider services, Guid number, OwnerMoveSurroundings surroundings)
    {
        var marker = MoveMarkerReader.Read(surroundings.MarkerPath);
        var outcome = await services.GetRequiredService<IOwnerMove>().CommitAsync(
            number, marker, services.GetRequiredService<SignInHandOverCheck>(), Now(services), CancellationToken.None);
        return outcome switch
        {
            OwnerMoveHandOver.Done => await EndAsync(surroundings.Output, CommitDone, SucceededExitCode),
            OwnerMoveHandOver.NoEmergencyLink => await EndAsync(surroundings.Error, StillRunning(NoEmergencyLinkReason, RestartStaysClosedNotice, number), RefusedExitCode),
            OwnerMoveHandOver.HouseNotConfirmed => await EndAsync(surroundings.Error, StillRunning(NotConfirmedReason, RestartHandsOverNotice, number), RefusedExitCode),
            _ => await EndAsync(surroundings.Error, CommitRefusedMessage, RefusedExitCode),
        };
    }

    // The other app holds the account by now, so ending the move here alone is no way out: only forward, or the way back.
    private static string StillRunning(string reason, string restartNotice, Guid number) =>
        $"{reason} Nothing was changed and the move still runs. Remove the cause and run auditus-owner {CommitSwitch} {MoveNumber.Text(number)} again, "
        + $"or take the sign-in back: auditus-owner {BackSwitch} {ConfirmSwitch}. {restartNotice}";

    private static async Task<int> AbortAsync(IServiceProvider services, Guid number, OwnerMoveSurroundings surroundings) =>
        await services.GetRequiredService<IOwnerMove>().AbortAsync(number, IsMarkerPresent(surroundings), Now(services), CancellationToken.None)
            ? await EndAsync(surroundings.Output, AbortDone, SucceededExitCode)
            : await EndAsync(surroundings.Error, AbortRefusedMessage, RefusedExitCode);

    private static async Task<int> TakeBackAsync(IServiceProvider services, OwnerMoveSurroundings surroundings)
    {
        var codeFile = OwnerResetCommandLine.SetupCodePath(services.GetRequiredService<IConfiguration>());
        var outcome = await services.GetRequiredService<IOwnerMove>().TakeBackAsync(
            MoveMarkerReader.Read(surroundings.MarkerPath), () => SetupCodeFile.TryDelete(codeFile), Now(services), CancellationToken.None);
        switch (outcome)
        {
            case OwnerMoveBack.Done:
            case OwnerMoveBack.DoneBefore:
                await surroundings.Output.WriteLineAsync(outcome == OwnerMoveBack.Done ? DoneNotice : DoneBeforeNotice);
                return await EndAsync(surroundings.Output, BackDone, SucceededExitCode);
            case OwnerMoveBack.SetupCodeKept:
                return await EndAsync(
                    surroundings.Error, $"The old setup code file could not be deleted, so nothing was changed; delete it by hand and try again: {codeFile}", FailedExitCode);
            case OwnerMoveBack.MarkerUnreadable:
                return await EndAsync(surroundings.Error, MarkerUnreadableMessage, RefusedExitCode);
            default:
                return await EndAsync(surroundings.Error, NothingToTakeBackMessage, RefusedExitCode);
        }
    }

    private static bool IsMarkerPresent(OwnerMoveSurroundings surroundings) =>
        MoveMarkerReader.Read(surroundings.MarkerPath).State != MoveMarkerState.Absent;

    private static DateTime Now(IServiceProvider services) => services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

    private static async Task<int> EndAsync(TextWriter writer, string text, int exitCode)
    {
        await writer.WriteLineAsync(text);
        return exitCode;
    }

    private static WebApplication BuildHost(string[] settings, bool withKeyRing, bool asksHouse)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = settings });
        builder.Configuration.AddAuditusSecretFiles();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddAuditusDatabase(builder.Configuration);
        builder.Services.AddScoped<IOwnerMove, OwnerMove>();
        if (withKeyRing)
        {
            builder.Services.AddAuditusDataProtection(builder.Configuration);
            builder.Services.Configure<KeyManagementOptions>(keys => keys.AutoGenerateKeys = false);
            builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        }

        if (asksHouse)
        {
            AddHouseQuestion(builder);
        }

        return builder.Build();
    }

    // The library registers more than this command registers the needs of, so only what is asked for is resolved, nothing is validated ahead.
    private static void AddHouseQuestion(WebApplicationBuilder builder)
    {
        builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
        builder.Services.AddScoped<IOwnerAccountRepository, OwnerAccountRepository>();
        builder.Services.AddScoped<IOwnerSessionRepository, OwnerSessionRepository>();
        builder.Services.AddScoped<ISignInEventRepository, SignInEventRepository>();
        builder.Services.AddScoped<SignInEventRecorder>();
        builder.Services.AddScoped<DerivedOwnerSessionIssuer>();
        builder.Services.AddScoped<EmergencyOwnerSessionIssuer>();
        builder.Services.AddScoped<IHouseConnection, HouseConnection>();
        builder.Services.AddAuditusCogiArtCommon(builder.Configuration, builder.Environment.IsDevelopment());
    }
}
