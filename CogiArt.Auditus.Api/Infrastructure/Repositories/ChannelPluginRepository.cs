// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the installed channel plugins. An install is an insert that the primary key decides in a race; an update locks the row and
/// writes only while it still has the hash the caller previewed against; removing counts the accounts and deletes in one transaction, and the restricting
/// foreign key from <c>source_account.plugin_id</c> refuses a delete that an account added meanwhile would orphan. Switching a plugin on
/// clears the error PluginMissing (and no other) on its accounts in the same transaction.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ChannelPluginRepository(AuditusDbContext context) : IChannelPluginRepository
{
    public Task<ChannelPlugin?> FindAsync(string pluginId, CancellationToken cancellationToken) =>
        context.ChannelPlugins.AsNoTracking().FirstOrDefaultAsync(plugin => plugin.Id == pluginId, cancellationToken);

    public async Task<IReadOnlyList<ChannelPluginListing>> ListAsync(CancellationToken cancellationToken) =>
        await context.ChannelPlugins.AsNoTracking()
            .OrderBy(plugin => plugin.Name).ThenBy(plugin => plugin.Id)
            .Select(plugin => new ChannelPluginListing(
                plugin, context.SourceAccounts.Count(account => account.PluginId == plugin.Id)))
            .ToListAsync(cancellationToken);

    public async Task<ChannelPluginSaveResult> SaveAsync(
        ChannelPlugin plugin, string? expectedSha256, CancellationToken cancellationToken)
    {
        if (expectedSha256 is not null)
        {
            return await UpdateAsync(plugin, expectedSha256, _ => false, cancellationToken);
        }

        if (await context.ChannelPlugins.AnyAsync(stored => stored.Id == plugin.Id, cancellationToken))
        {
            return ChannelPluginSaveResult.Conflict;
        }

        return await InsertAsync(plugin, cancellationToken);
    }

    public async Task<ChannelPluginSaveResult> UpdateAsync(
        ChannelPlugin plugin, string expectedSha256, Func<IReadOnlyList<string>, bool> fieldsInUse, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var stored = await context.Database
            .SqlQuery<string>($"SELECT sha256 AS \"Value\" FROM channel_plugin WHERE id = {plugin.Id} FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (stored.Count == 0 || !string.Equals(stored[0], expectedSha256, StringComparison.Ordinal))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ChannelPluginSaveResult.Conflict;
        }

        var settings = await context.SourceAccounts.AsNoTracking()
            .Where(account => account.Kind == SourceKind.Plugin && account.PluginId == plugin.Id && account.PluginSettings != null)
            .Select(account => account.PluginSettings!)
            .ToListAsync(cancellationToken);
        if (fieldsInUse(settings))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ChannelPluginSaveResult.FieldInUse;
        }

        var updated = await context.ChannelPlugins
            .Where(stored => stored.Id == plugin.Id && stored.Sha256 == expectedSha256)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(stored => stored.Version, plugin.Version)
                    .SetProperty(stored => stored.Name, plugin.Name)
                    .SetProperty(stored => stored.Package, plugin.Package)
                    .SetProperty(stored => stored.Sha256, plugin.Sha256)
                    .SetProperty(stored => stored.IsSigned, plugin.IsSigned)
                    .SetProperty(stored => stored.OpenLinkHost, plugin.OpenLinkHost)
                    .SetProperty(stored => stored.OpenLink, plugin.OpenLink)
                    .SetProperty(stored => stored.HostFieldKey, plugin.HostFieldKey)
                    .SetProperty(stored => stored.UpdatedUtc, plugin.UpdatedUtc),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return updated > 0 ? ChannelPluginSaveResult.Updated : ChannelPluginSaveResult.Conflict;
    }

    public async Task<IReadOnlyDictionary<string, string>> ListNamesAsync(CancellationToken cancellationToken) =>
        await context.ChannelPlugins.AsNoTracking()
            .Select(plugin => new { plugin.Id, plugin.Name })
            .ToDictionaryAsync(plugin => plugin.Id, plugin => plugin.Name, StringComparer.Ordinal, cancellationToken);

    private async Task<ChannelPluginSaveResult> InsertAsync(ChannelPlugin plugin, CancellationToken cancellationToken)
    {
        var row = new ChannelPlugin
        {
            Id = plugin.Id,
            Version = plugin.Version,
            Name = plugin.Name,
            Package = plugin.Package,
            Sha256 = plugin.Sha256,
            IsSigned = plugin.IsSigned,
            IsEnabled = true,
            OpenLinkHost = plugin.OpenLinkHost,
            OpenLink = plugin.OpenLink,
            HostFieldKey = plugin.HostFieldKey,
            InstalledUtc = plugin.InstalledUtc,
            UpdatedUtc = plugin.UpdatedUtc,
        };
        context.ChannelPlugins.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return ChannelPluginSaveResult.Installed;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(row).State = EntityState.Detached;
            return ChannelPluginSaveResult.Conflict;
        }
    }

    public async Task<bool> SetEnabledAsync(string pluginId, bool enabled, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var switched = await context.ChannelPlugins
            .Where(plugin => plugin.Id == pluginId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(plugin => plugin.IsEnabled, enabled).SetProperty(plugin => plugin.UpdatedUtc, updatedUtc),
                cancellationToken) > 0;
        if (switched && enabled)
        {
            await context.SourceAccounts
                .Where(account => account.PluginId == pluginId && account.LastError == SourceAccountErrors.PluginMissing)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastError, (string?)null), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return switched;
    }

    public async Task<ChannelPluginRemoval> RemoveAsync(string pluginId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var accounts = await context.SourceAccounts.CountAsync(account => account.PluginId == pluginId, cancellationToken);
        if (accounts > 0)
        {
            return new ChannelPluginRemoval(ChannelPluginRemoveResult.InUse, accounts);
        }

        int removed;
        try
        {
            removed = await context.ChannelPlugins.Where(plugin => plugin.Id == pluginId).ExecuteDeleteAsync(cancellationToken);
        }
        catch (Exception exception) when (IsForeignKeyViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new ChannelPluginRemoval(
                ChannelPluginRemoveResult.InUse,
                await context.SourceAccounts.CountAsync(account => account.PluginId == pluginId, CancellationToken.None));
        }

        await transaction.CommitAsync(cancellationToken);
        return removed > 0
            ? new ChannelPluginRemoval(ChannelPluginRemoveResult.Removed, 0)
            : new ChannelPluginRemoval(ChannelPluginRemoveResult.NotFound, 0);
    }

    private static bool IsForeignKeyViolation(Exception exception) =>
        (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState
            is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation;
}
