// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The server reset of every way in (login design §7.1), the same statements as <c>scripts/reset-password.ps1</c>, in one transaction:
/// the owner row is locked first, as every change that ends sessions does, so the two never wait for each other's rows; then
/// the waiting link codes are deleted; a second statement removes the owner row (with it the password hash, the authenticator,
/// and by cascading foreign keys the recovery codes, the passkeys, the sessions and the MCP tokens), revokes every active app link,
/// lifts every lock of the sign-in brake and writes one <c>SignInReset</c> row to the sign-in log. Mailboxes, notes,
/// providers and settings stay, among them the recipient of the notifications, the AI providers with their addresses and the accounts:
/// a stranger who was signed in may have changed them, so the owner checks them after the new setup. On request the recipient (bot and
/// paired chat) is removed in the same transaction, before the reset row is written, so the alert of the reset never reaches a
/// recipient a stranger set. Unlike design §7.1 the owner row is removed, not emptied, as the existing script does; the next start
/// then asks for the setup again (in the internet mode with a new setup code). While the own door is closed (<see cref="OwnDoor"/>)
/// nothing is reset and nothing changes, decided under the same row lock.
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class OwnerReset(AuditusDbContext context)
{
    /// <summary>Whether an owner exists; changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the query</param>
    public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => context.OwnerAccounts.AnyAsync(cancellationToken);

    /// <summary>Whether another app handles the sign-in of this installation; changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the queries</param>
    public async Task<bool> IsSignInElsewhereAsync(CancellationToken cancellationToken) =>
        await OwnerExistsAsync(cancellationToken) && !await context.OwnerAccounts.AnyAsync(OwnDoor.OpenRow, cancellationToken);

    /// <summary>Removes the owner, lifts every lock, disconnects every connected app and logs the reset, in one transaction; on request
    /// removes the recipient first. A waiting link code has no app yet and is deleted; an active link stays as a revoked row, so the app is
    /// told and drops its copy. The codes are deleted by a statement of their own: it waits for an exchange that holds a code, so the
    /// statement after it sees the app that exchange connected and revokes it.</summary>
    /// <param name="occurredUtc">The time of the reset for the sign-in log</param>
    /// <param name="clearRecipient">True to remove the bot and the paired chat of the notifications too</param>
    /// <param name="cancellationToken">Cancels the statements</param>
    /// <returns>What happened</returns>
    public async Task<OwnerResetOutcome> ResetAsync(DateTime occurredUtc, bool clearRecipient, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (await IsSignInElsewhereAsync(cancellationToken))
        {
            return OwnerResetOutcome.SignInElsewhere;
        }

        var existed = await OwnerExistsAsync(cancellationToken);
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

        await context.Database.ExecuteSqlAsync($"DELETE FROM app_link_client WHERE state = 'Waiting'", cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            WITH removed AS (DELETE FROM owner_account RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1),
                disconnected AS (UPDATE app_link_client SET state = 'Revoked', revoked_utc = {occurredUtc} WHERE state = 'Active' RETURNING 1)
            INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)
            VALUES ({Guid.NewGuid()}, {occurredUtc}, {(short)SignInEventKind.SignInReset}, {(short)SignInEventOutcome.Succeeded},
                    {(short)DevicePlatform.Unknown}, {(short)DeviceBrowser.Other})
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return existed ? OwnerResetOutcome.Removed : OwnerResetOutcome.NoOwner;
    }
}
