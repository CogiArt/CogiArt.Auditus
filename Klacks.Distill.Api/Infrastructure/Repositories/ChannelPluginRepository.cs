// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the installed channel plugins. An install is an insert that the primary key decides in a race; an update is one conditional
/// write on the hash the caller previewed against; removing counts the accounts and deletes in one transaction, and the restricting
/// foreign key from <c>source_account.plugin_id</c> refuses a delete that an account added meanwhile would orphan.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ChannelPluginRepository(DistillDbContext context) : IChannelPluginRepository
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
            return updated > 0 ? ChannelPluginSaveResult.Updated : ChannelPluginSaveResult.Conflict;
        }

        if (await context.ChannelPlugins.AnyAsync(stored => stored.Id == plugin.Id, cancellationToken))
        {
            return ChannelPluginSaveResult.Conflict;
        }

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

    public async Task<bool> SetEnabledAsync(string pluginId, bool enabled, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.ChannelPlugins
            .Where(plugin => plugin.Id == pluginId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(plugin => plugin.IsEnabled, enabled).SetProperty(plugin => plugin.UpdatedUtc, updatedUtc),
                cancellationToken) > 0;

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
