// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The server reset of every way in (login design §7.1), the same statements as <c>scripts/reset-password.ps1</c>, in one transaction:
/// the MCP token table is locked first and then the owner row, the order in which a new token takes them, so the two cannot deadlock;
/// the owner row is locked before anything is written, as every change that ends sessions does, so the two never wait for each other's rows; then
/// the library's rows of sessions from another app become sign-offs, the emergency links end, the waiting link codes are deleted, the
/// waiting pairing code of the browser extension is cleared and then, by a statement of its own,
/// every paired extension is revoked; a last statement removes the owner row (with it the password hash, the authenticator,
/// and by cascading foreign keys the recovery codes, the passkeys, the sessions and the MCP tokens), revokes every active app link,
/// lifts every lock of the sign-in brake and writes one <c>SignInReset</c> row to the sign-in log. Mailboxes, notes,
/// providers and settings stay, among them the recipient of the notifications, the AI providers with their addresses and the accounts:
/// a stranger who was signed in may have changed them, so the owner checks them after the new setup. On request the recipient (bot and
/// paired chat) is removed in the same transaction, before the reset row is written, so the alert of the reset never reaches a
/// recipient a stranger set. Unlike design §7.1 the owner row is removed, not emptied, as the existing script does; the next start
/// then asks for the setup again (in the internet mode with a new setup code). Decided under the same row lock: with the mark
/// <see cref="OwnDoorMarks.AtHouse"/> the owner row stays (password, authenticator and recovery codes are reset in the app that handles
/// the sign-in, so the own door stays closed) while the sessions, passkeys, MCP tokens and announced changes end, the credential version
/// is raised and locks, app links and paired extensions are ended as above; with any other mark nothing changes. The connection to
/// the app that handles the sign-in always stays.
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class OwnerReset(AuditusDbContext context)
{
    /// <summary>Whether an owner exists; changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the query</param>
    public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => context.OwnerAccounts.AnyAsync(cancellationToken);

    /// <summary>Whether the reset refuses: the owner row carries a mark other than <see cref="OwnDoorMarks.AtHouse"/>. Changes
    /// nothing.</summary>
    /// <param name="cancellationToken">Cancels the query</param>
    public Task<bool> IsRefusedAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AnyAsync(owner => owner.OwnDoorMark != null && owner.OwnDoorMark != OwnDoorMarks.AtHouse, cancellationToken);

    /// <summary>Whether another app handles the sign-in, so a reset keeps the owner row; changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the query</param>
    public Task<bool> IsSignInAtHouseAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AnyAsync(owner => owner.OwnDoorMark == OwnDoorMarks.AtHouse, cancellationToken);

    /// <summary>Removes the owner, lifts every lock, disconnects every connected app and paired browser extension and logs the reset, in one transaction; on request
    /// removes the recipient first. A waiting link code has no app yet and is deleted; an active link stays as a revoked row, so the app is
    /// told and drops its copy. The codes are deleted by a statement of their own: it waits for an exchange that holds a code, so the
    /// statement after it sees the app that exchange connected and revokes it. A session that came from another app goes with the owner
    /// like every session; the library's row of it, which no foreign key ties to it, becomes a sign-off, so that app learns it ended.</summary>
    /// <param name="occurredUtc">The time of the reset for the sign-in log</param>
    /// <param name="clearRecipient">True to remove the bot and the paired chat of the notifications too</param>
    /// <param name="cancellationToken">Cancels the statements</param>
    /// <returns>What happened</returns>
    public async Task<OwnerResetOutcome> ResetAsync(DateTime occurredUtc, bool clearRecipient, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (await IsRefusedAsync(cancellationToken))
        {
            return OwnerResetOutcome.Refused;
        }

        var existed = await OwnerExistsAsync(cancellationToken);
        var atHouse = await IsSignInAtHouseAsync(cancellationToken);
        if (clearRecipient)
        {
            await context.OwnerNotificationSettings.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.ProtectedBotToken, (string?)null)
                    .SetProperty(setting => setting.BotUserName, (string?)null)
                    .SetProperty(setting => setting.ChatId, (long?)null)
                    .SetProperty(setting => setting.PairedUtc, (DateTime?)null)
                    .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.NotConfigured)
                    .SetProperty(setting => setting.UpdatedUtc, occurredUtc),
                cancellationToken);
        }

        await context.SignOffDerivedSessionsAsync(occurredUtc, cancellationToken);
        await context.EndEmergencyLinksAsync(occurredUtc, cancellationToken);
        await context.Database.ExecuteSqlAsync($"DELETE FROM app_link_client WHERE state = 'Waiting'", cancellationToken);
        await context.ChannelVaults
            .Where(vault => vault.PairingCodeHash != null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(vault => vault.PairingCodeHash, (string?)null)
                    .SetProperty(vault => vault.PairingCodeExpiresUtc, (DateTime?)null)
                    .SetProperty(vault => vault.PairingCodeFailures, 0)
                    .SetProperty(vault => vault.UpdatedUtc, occurredUtc),
                cancellationToken);
        await context.VaultDevices
            .Where(device => device.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(device => device.RevokedUtc, occurredUtc), cancellationToken);
        if (atHouse)
        {
            await context.OwnerAccounts.ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), cancellationToken);
            await context.OwnerSessions.ExecuteDeleteAsync(cancellationToken);
            await context.OwnerPasskeys.ExecuteDeleteAsync(cancellationToken);
            // The row of another app stays revoked: it holds the owner's no, and only a new yes issues again.
            await context.Set<McpAccessToken>().Where(token => token.IssuedFor == null).ExecuteDeleteAsync(cancellationToken);
            await context.Set<McpAccessToken>()
                .Where(token => token.RevokedUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(token => token.RevokedUtc, occurredUtc)
                        .SetProperty(token => token.RenewalHash, (string?)null)
                        .SetProperty(token => token.RenewalSuffix, (string?)null)
                        .SetProperty(token => token.RenewalExpiresUtc, (DateTime?)null)
                        .SetProperty(token => token.RenewalSetUtc, (DateTime?)null),
                    cancellationToken);
            await context.PendingSecurityChanges.ExecuteDeleteAsync(cancellationToken);
            await context.SignInCancelNotices.ExecuteDeleteAsync(cancellationToken);
        }

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            WITH removed AS (DELETE FROM owner_account WHERE own_door_mark IS NULL RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1),
                disconnected AS (UPDATE app_link_client SET state = 'Revoked', revoked_utc = {occurredUtc} WHERE state = 'Active' RETURNING 1)
            INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)
            VALUES ({Guid.NewGuid()}, {occurredUtc}, {(short)SignInEventKind.SignInReset}, {(short)SignInEventOutcome.Succeeded},
                    {(short)DevicePlatform.Unknown}, {(short)DeviceBrowser.Other})
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (atHouse)
        {
            return OwnerResetOutcome.AccessEnded;
        }

        return existed ? OwnerResetOutcome.Removed : OwnerResetOutcome.NoOwner;
    }
}
