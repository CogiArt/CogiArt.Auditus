// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Stores the installed channel plugins (design section 4). Every write commits immediately.
/// </summary>
public interface IChannelPluginRepository
{
    /// <summary>The plugin with its package, or null when it is not installed.</summary>
    Task<ChannelPlugin?> FindAsync(string pluginId, CancellationToken cancellationToken);

    /// <summary>Every installed plugin with its package and the count of its accounts, ordered by name.</summary>
    Task<IReadOnlyList<ChannelPluginListing>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Installs the plugin when <paramref name="expectedSha256"/> is null and no plugin of that id exists, or updates package, version,
    /// name, hash, signature flag and open-link host when the stored plugin still has the hash <paramref name="expectedSha256"/>; the
    /// enabled switch and the installation time are kept on an update, and a new plugin is stored enabled. Anything else is a conflict.
    /// </summary>
    Task<ChannelPluginSaveResult> SaveAsync(ChannelPlugin plugin, string? expectedSha256, CancellationToken cancellationToken);

    /// <summary>
    /// Updates the plugin like <see cref="SaveAsync"/> with an expected hash, in one transaction that first locks the plugin row
    /// (<c>FOR UPDATE</c>): the stored settings of its accounts are read under that lock and handed to <paramref name="fieldsInUse"/>,
    /// and an account insert, which needs a share lock on the row, waits until the update ends. The enabled switch is kept.
    /// </summary>
    /// <param name="plugin">The new row</param>
    /// <param name="expectedSha256">The hash the stored plugin must still have</param>
    /// <param name="fieldsInUse">Answers true when the update would drop or retype a field these stored settings use</param>
    /// <param name="cancellationToken">Cancels the update</param>
    Task<ChannelPluginSaveResult> UpdateAsync(
        ChannelPlugin plugin, string expectedSha256, Func<IReadOnlyList<string>, bool> fieldsInUse, CancellationToken cancellationToken);

    /// <summary>The untranslated manifest name of every installed plugin by plugin id (shown for plugin accounts).</summary>
    Task<IReadOnlyDictionary<string, string>> ListNamesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Switches the plugin on or off; false when it is not installed. Switching on clears the error PluginMissing (no other error) on
    /// its accounts in the same transaction, so they do not show it until the next pass.
    /// </summary>
    Task<bool> SetEnabledAsync(string pluginId, bool enabled, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Removes the plugin in one transaction only when no account uses it (the foreign key decides a race).</summary>
    Task<ChannelPluginRemoval> RemoveAsync(string pluginId, CancellationToken cancellationToken);
}
