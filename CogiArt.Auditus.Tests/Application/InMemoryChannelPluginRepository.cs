// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Installed channel plugins in memory, for handler and reader tests: the same results as the database repository for install,
/// conditional update, switch and removal (removal counts the accounts a test sets in <see cref="Accounts"/>).
/// </summary>
public sealed class InMemoryChannelPluginRepository : IChannelPluginRepository
{
    public Dictionary<string, ChannelPlugin> Plugins { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Accounts { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, List<string>> Settings { get; } = new(StringComparer.Ordinal);

    public Task<ChannelPlugin?> FindAsync(string pluginId, CancellationToken cancellationToken) =>
        Task.FromResult(Plugins.GetValueOrDefault(pluginId));

    public Task<IReadOnlyList<ChannelPluginListing>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChannelPluginListing>>(Plugins.Values
            .OrderBy(plugin => plugin.Name, StringComparer.Ordinal)
            .Select(plugin => new ChannelPluginListing(plugin, Accounts.GetValueOrDefault(plugin.Id)))
            .ToList());

    public Task<ChannelPluginSaveResult> SaveAsync(ChannelPlugin plugin, string? expectedSha256, CancellationToken cancellationToken)
    {
        var stored = Plugins.GetValueOrDefault(plugin.Id);
        if (expectedSha256 is null)
        {
            if (stored is not null)
            {
                return Task.FromResult(ChannelPluginSaveResult.Conflict);
            }

            plugin.IsEnabled = true;
            Plugins[plugin.Id] = plugin;
            return Task.FromResult(ChannelPluginSaveResult.Installed);
        }

        if (stored is null || stored.Sha256 != expectedSha256)
        {
            return Task.FromResult(ChannelPluginSaveResult.Conflict);
        }

        plugin.IsEnabled = stored.IsEnabled;
        plugin.InstalledUtc = stored.InstalledUtc;
        Plugins[plugin.Id] = plugin;
        return Task.FromResult(ChannelPluginSaveResult.Updated);
    }

    public async Task<ChannelPluginSaveResult> UpdateAsync(
        ChannelPlugin plugin, string expectedSha256, Func<IReadOnlyList<string>, bool> fieldsInUse, CancellationToken cancellationToken) =>
        fieldsInUse(Settings.GetValueOrDefault(plugin.Id) ?? [])
            ? ChannelPluginSaveResult.FieldInUse
            : await SaveAsync(plugin, expectedSha256, cancellationToken);

    public Task<IReadOnlyDictionary<string, string>> ListNamesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(
            Plugins.Values.ToDictionary(plugin => plugin.Id, plugin => plugin.Name, StringComparer.Ordinal));

    public Task<bool> SetEnabledAsync(string pluginId, bool enabled, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (!Plugins.TryGetValue(pluginId, out var plugin))
        {
            return Task.FromResult(false);
        }

        plugin.IsEnabled = enabled;
        plugin.UpdatedUtc = updatedUtc;
        return Task.FromResult(true);
    }

    public Task<ChannelPluginRemoval> RemoveAsync(string pluginId, CancellationToken cancellationToken)
    {
        var accounts = Accounts.GetValueOrDefault(pluginId);
        if (!Plugins.ContainsKey(pluginId))
        {
            return Task.FromResult(new ChannelPluginRemoval(ChannelPluginRemoveResult.NotFound, 0));
        }

        if (accounts > 0)
        {
            return Task.FromResult(new ChannelPluginRemoval(ChannelPluginRemoveResult.InUse, accounts));
        }

        Plugins.Remove(pluginId);
        return Task.FromResult(new ChannelPluginRemoval(ChannelPluginRemoveResult.Removed, 0));
    }
}
