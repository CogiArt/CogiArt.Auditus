// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// What one plugin run gets: the package, the non-secret field values (the host field included), the secret field values and, except
/// for <c>check</c>, the account identity. The string form names the plugin id only.
/// </summary>
/// <param name="Package">The validated package</param>
/// <param name="Settings">The non-secret field values by key</param>
/// <param name="Secrets">The secret field values</param>
/// <param name="Account">The account identity, or null for <c>check</c></param>
public sealed record PluginRunInput(
    ChannelPluginPackage Package, IReadOnlyDictionary<string, string> Settings, PluginSecretValues Secrets, PluginAccountIdentity? Account)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("PluginId = ").Append(Package.Manifest.Id);
        return true;
    }
}
