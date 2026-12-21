// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// What a run of a channel plugin account needs, read from what Auditus stored: the installed package by the account's plugin id (a
/// missing or switched-off plugin gives <see cref="SourceAccountErrors.PluginMissing"/> without any run, a stored package that no
/// longer reads gives <see cref="SourceAccountErrors.PluginFailed"/>), and the run input from the stored settings, the decrypted secret
/// JSON and the stored user id and name. Never logs or returns a value of a field.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="reader">Reads and checks a stored package again</param>
public sealed class PluginAccountRuntime(IChannelPluginRepository plugins, PluginPackageReader reader)
{
    /// <param name="pluginId">The account's plugin id</param>
    /// <param name="cancellationToken">Cancels the read</param>
    public async Task<PluginRuntimeLoad> LoadAsync(string? pluginId, CancellationToken cancellationToken)
    {
        var plugin = string.IsNullOrEmpty(pluginId) ? null : await plugins.FindAsync(pluginId, cancellationToken);
        if (plugin is null || !plugin.IsEnabled)
        {
            return new PluginRuntimeLoad(null, SourceAccountErrors.PluginMissing);
        }

        var read = reader.Read(plugin.Package);
        return read.IsOk && string.Equals(read.Package.Manifest.Id, plugin.Id, StringComparison.Ordinal)
            ? new PluginRuntimeLoad(read.Package, null)
            : new PluginRuntimeLoad(null, SourceAccountErrors.PluginFailed);
    }

    /// <summary>
    /// The input of a read of a stored account, or null when its settings, its secret JSON or its user id are unusable.
    /// </summary>
    /// <param name="package">The installed package</param>
    /// <param name="account">The stored account</param>
    /// <param name="secretJson">The decrypted secret JSON of the account</param>
    public static PluginRunInput? InputFor(ChannelPluginPackage package, SourceAccount account, string secretJson)
    {
        var settings = PluginFieldValues.Read(account.PluginSettings);
        var secrets = PluginFieldValues.Read(secretJson);
        if (settings is null || secrets is null || string.IsNullOrEmpty(account.PluginUserId))
        {
            return null;
        }

        return new PluginRunInput(
            package, settings, new PluginSecretValues(secrets), new PluginAccountIdentity(account.PluginUserId, account.UserName));
    }
}
