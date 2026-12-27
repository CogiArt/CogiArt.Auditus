// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The command after a restore: <c>CogiArt.Auditus.Api --after-restore</c> lists the access <see cref="AfterRestoreCleanup"/> would
/// end and changes nothing; <c>--after-restore --confirm</c> ends it. The confirmed run uses the host of the API, without starting
/// it: first the same start check as a start (with the key ring never getting a new key, so a key ring that does not belong to the
/// installation refuses), then the migration, then the cleanup, then a lasting no for every app root may issue a token for, because the
/// backup may be older than a no. A database that carries a migration this program does not know is
/// refused. Every failure returns <see cref="FailedExitCode"/>, and the service must then stay stopped. Nothing it prints names a
/// password, a code or a token.
/// </summary>
public static class AfterRestoreCommandLine
{
    public const string AfterRestoreSwitch = "--after-restore";
    public const string ConfirmSwitch = "--confirm";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;

    /// <summary>
    /// The last line of a confirmed run that succeeded. A script needs it together with the exit code, because
    /// <c>systemd-run --wait</c> reports exit code 0 for a command ended by SIGTERM.
    /// </summary>
    public const string DoneLine = "after-restore=done";

    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";
    private const string NotInThisDatabase = "not in this database yet";

    private const string ToolsOffNotice =
        "External AI tools (MCP) are off; only the owner switches them on again, in the settings. An app on this server that read Auditus needs a new yes after that.";

    private const string KeptNotice =
        "These stay as they were in the backup. Check them after the start: change the password if it was changed since the backup, remove the authenticator and passkeys you no longer have, and generate new recovery codes, because codes already used may be valid again. Also check the notification recipient, the AI providers and their addresses, and the accounts. A passkey that was still waiting when the backup was made is removed, also one you confirmed after that; add it again if it is yours.";

    /// <summary>True only when the first argument is exactly <see cref="AfterRestoreSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) =>
        args.Length > 0 && string.Equals(args[0], AfterRestoreSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ConfirmSwitch"/> comes right after the switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsConfirmed(string[] args) =>
        IsRequested(args) && args.Length > 1 && string.Equals(args[1], ConfirmSwitch, StringComparison.Ordinal);

    /// <summary>The arguments the configuration reads: all after the switch and its confirmation.</summary>
    /// <param name="args">The command line arguments</param>
    public static string[] ConfigurationArguments(string[] args) =>
        IsRequested(args) ? args.Skip(IsConfirmed(args) ? 2 : 1).ToArray() : args;

    /// <summary>The run without confirmation: reads the database only.</summary>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="output">Receives the list</param>
    /// <param name="error">Receives the failure</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> ListAsync(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ConfigurationArguments(args) });
            builder.Configuration.AddAuditusSecretFiles();
            builder.Logging.AddFilter(EntityFrameworkCategory, LogLevel.None);
            builder.Services.AddAuditusDatabase(builder.Configuration);
            builder.Services.AddScoped<AfterRestoreCleanup>();
            await using var app = builder.Build();
            await using var scope = app.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AuditusDbContext>();
            await output.WriteLineAsync($"Database: {DatabaseName(context)}");
            var pending = (await context.Database.GetPendingMigrationsAsync()).Count();
            if (pending > 0)
            {
                await output.WriteLineAsync($"The database is older than this program ({pending} migrations pending); {ConfirmSwitch} migrates it first.");
            }

            var cleanup = scope.ServiceProvider.GetRequiredService<AfterRestoreCleanup>();
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            await output.WriteLineAsync($"Run again with {ConfirmSwitch} to end:");
            await WriteAccessAsync(output, await cleanup.FindAsync(now, CancellationToken.None));
            await WriteKeptAsync(output, await cleanup.FindKeptAsync(now, CancellationToken.None));
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The database could not be read ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    /// <summary>The confirmed run on the built, not started host of the API.</summary>
    /// <param name="services">The services of the host</param>
    /// <param name="output">Receives what was ended</param>
    /// <param name="error">Receives the failure</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> ConfirmAsync(IServiceProvider services, TextWriter output, TextWriter error)
    {
        try
        {
            await services.RunAuditusHostingStartCheckAsync(CancellationToken.None);
            await using var scope = services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AuditusDbContext>();
            await output.WriteLineAsync($"Database: {DatabaseName(context)}");
            var unknown = (await context.Database.GetAppliedMigrationsAsync()).Except(context.Database.GetMigrations()).Count();
            if (unknown > 0)
            {
                await error.WriteLineAsync("The database is newer than this program; nothing was changed. Install the release that made the backup, or a later one.");
                return FailedExitCode;
            }

            await context.Database.MigrateAsync();
            var cleanup = new AfterRestoreCleanup(context);
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var ended = await cleanup.EndAsync(now, CancellationToken.None);
            if (await context.OwnerAccounts.AnyAsync())
            {
                await scope.ServiceProvider.GetRequiredService<McpAppTokenService>().RevokeAllAsync(CancellationToken.None);
            }

            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AfterRestoreCommandLine))
                .LogWarning("Access ended after a restore: {Ended}", ended);
            await output.WriteLineAsync("Ended:");
            await WriteAccessAsync(output, ended);
            await output.WriteLineAsync(ToolsOffNotice);
            await WriteKeptAsync(output, await cleanup.FindKeptAsync(now, CancellationToken.None));
            await output.WriteLineAsync(DoneLine);
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}). Do not start Auditus before it succeeds.");
            if (exception is InvalidOperationException)
            {
                await error.WriteLineAsync(exception.Message);
            }

            return FailedExitCode;
        }
    }

    private static async Task WriteAccessAsync(TextWriter output, AfterRestoreAccess access)
    {
        await output.WriteLineAsync($"  sign-ins: {Show(access.Sessions)}");
        await output.WriteLineAsync($"  tokens of AI tools: {Show(access.McpTokens)}");
        await output.WriteLineAsync($"  connected apps: {Show(access.AppConnections)}");
        await output.WriteLineAsync($"  waiting link codes: {Show(access.WaitingLinkCodes)}");
        await output.WriteLineAsync($"  browser extension devices: {Show(access.ExtensionDevices)}");
        await output.WriteLineAsync($"  waiting extension pairing codes: {Show(access.ExtensionPairingCodes)}");
        await output.WriteLineAsync($"  announced changes and passkey waits: {Show(access.AnnouncedChanges)}");
        await output.WriteLineAsync($"  passkeys still waiting: {Show(access.WaitingPasskeys)}");
    }

    private static async Task WriteKeptAsync(TextWriter output, AfterRestoreKept kept)
    {
        await output.WriteLineAsync("Kept:");
        await output.WriteLineAsync($"  owner with password: {Show(kept.Owners)}");
        await output.WriteLineAsync($"  authenticator app: {Show(kept.Authenticators)}");
        await output.WriteLineAsync($"  passkeys: {Show(kept.Passkeys)}");
        await output.WriteLineAsync($"  unused recovery codes: {Show(kept.UnusedRecoveryCodes)}");
        await output.WriteLineAsync(KeptNotice);
    }

    private static string Show(int? count) => count?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? NotInThisDatabase;

    private static string DatabaseName(AuditusDbContext context)
    {
        var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());
        return $"{connection.Database} on {connection.Host}";
    }
}
