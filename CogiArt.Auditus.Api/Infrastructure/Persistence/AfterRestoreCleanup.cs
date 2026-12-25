// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// Ends the access a restore brings back: in one transaction, the MCP token table and then the owner row
/// locked first (the order of a new token), it revokes every session, token of an AI
/// tool, connected app and browser extension device, deletes waiting link and pairing codes, announced changes and the passkeys that
/// were still in their wait, and raises the credential version. As the library does after a restore, it also ends the emergency links,
/// deletes the rows of sessions from another app without telling that app, and forgets that the connection to it was made on this
/// server; the connection itself stays. Password, authenticator, the other passkeys and the recovery codes
/// stay. A passkey counts as waiting when its wait ended after the newest row of the sign-in log: that row is never newer than the
/// backup as long as the service has not run since the restore, so no passkey that waited when the backup was made is then missed.
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class AfterRestoreCleanup(AuditusDbContext context)
{
    /// <summary>What a run would end; changes nothing and also reads a database that is older than this program.</summary>
    /// <param name="nowUtc">The moment of the run</param>
    /// <param name="cancellationToken">Cancels the queries</param>
    public async Task<AfterRestoreAccess> FindAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var stateUtc = await TryReadStateUtcAsync(nowUtc, cancellationToken);
        return new AfterRestoreAccess(
            await CountAsync(context.OwnerSessions.Where(session => session.RevokedUtc == null), cancellationToken),
            await CountAsync(context.Set<McpAccessToken>().Where(token => token.RevokedUtc == null), cancellationToken),
            await CountAsync(context.Set<AppLinkClient>().Where(link => link.State == AppLinkClientState.Active), cancellationToken),
            await CountAsync(context.Set<AppLinkClient>().Where(link => link.State == AppLinkClientState.Waiting), cancellationToken),
            await CountAsync(context.VaultDevices.Where(device => device.RevokedUtc == null), cancellationToken),
            await CountAsync(context.ChannelVaults.Where(vault => vault.PairingCodeHash != null), cancellationToken),
            await CountAsync(context.PendingSecurityChanges, cancellationToken),
            await CountAsync(WaitingPasskeys(stateUtc), cancellationToken));
    }

    /// <summary>The ways in a run leaves alone.</summary>
    /// <param name="nowUtc">The moment of the run</param>
    /// <param name="cancellationToken">Cancels the queries</param>
    public async Task<AfterRestoreKept> FindKeptAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var stateUtc = await TryReadStateUtcAsync(nowUtc, cancellationToken);
        return new AfterRestoreKept(
            await CountAsync(context.OwnerAccounts, cancellationToken),
            await CountAsync(context.OwnerAccounts.Where(owner => owner.TotpEnrolledUtc != null), cancellationToken),
            await CountAsync(
                context.OwnerPasskeys.Where(passkey => passkey.UntrustedUntilUtc == null || passkey.UntrustedUntilUtc <= stateUtc),
                cancellationToken),
            await CountAsync(context.OwnerRecoveryCodes.Where(code => code.UsedUtc == null), cancellationToken));
    }

    /// <summary>Ends the access; needs a migrated database.</summary>
    /// <param name="nowUtc">The moment of the run</param>
    /// <param name="cancellationToken">Cancels the statements</param>
    /// <returns>What was ended</returns>
    public async Task<AfterRestoreAccess> EndAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        var stateUtc = await ReadStateUtcAsync(nowUtc, cancellationToken);
        var passkeys = await WaitingPasskeys(stateUtc).ExecuteDeleteAsync(cancellationToken);
        var announced = await context.PendingSecurityChanges.ExecuteDeleteAsync(cancellationToken);
        var sessions = await context.OwnerSessions
            .Where(session => session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), cancellationToken);
        var tokens = await context.Set<McpAccessToken>()
            .Where(token => token.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedUtc, nowUtc), cancellationToken);
        await context.EndEmergencyLinksAsync(nowUtc, cancellationToken);
        await context.Set<SignInDerivedSession>().ExecuteDeleteAsync(cancellationToken);
        await context.Set<AppLinkSource>().ExecuteUpdateAsync(
            setters => setters.SetProperty(source => source.SameServerLinkId, (Guid?)null), cancellationToken);
        var pairingCodes = await context.VoidWaitingPairingCodeAsync(nowUtc, cancellationToken);
        var codes = await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        var apps = await context.Set<AppLinkClient>()
            .Where(link => link.State == AppLinkClientState.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(link => link.State, AppLinkClientState.Revoked)
                    .SetProperty(link => link.RevokedUtc, nowUtc),
                cancellationToken);
        var devices = await context.VaultDevices
            .Where(device => device.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(device => device.RevokedUtc, nowUtc), cancellationToken);
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AfterRestoreAccess(sessions, tokens, apps, codes, devices, pairingCodes, announced, passkeys);
    }

    private IQueryable<OwnerPasskey> WaitingPasskeys(DateTime stateUtc) =>
        context.OwnerPasskeys.Where(passkey => passkey.UntrustedUntilUtc != null && passkey.UntrustedUntilUtc > stateUtc);

    private async Task<DateTime> ReadStateUtcAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var newest = await context.SignInEvents.MaxAsync(row => (DateTime?)row.OccurredUtc, cancellationToken);
        return newest is { } value && value < nowUtc ? value : nowUtc;
    }

    private async Task<DateTime> TryReadStateUtcAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadStateUtcAsync(nowUtc, cancellationToken);
        }
        catch (PostgresException exception) when (IsMissingSchema(exception))
        {
            return nowUtc;
        }
    }

    private static async Task<int?> CountAsync<T>(IQueryable<T> rows, CancellationToken cancellationToken)
    {
        try
        {
            return await rows.CountAsync(cancellationToken);
        }
        catch (PostgresException exception) when (IsMissingSchema(exception))
        {
            return null;
        }
    }

    private static bool IsMissingSchema(PostgresException exception) =>
        exception.SqlState is PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.UndefinedColumn;
}
