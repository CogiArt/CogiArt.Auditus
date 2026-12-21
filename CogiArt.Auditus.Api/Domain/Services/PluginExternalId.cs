// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Splits the stored external id of a plugin message (<see cref="PluginMessage.Key"/>: <c>id</c> or <c>conversation|id</c>) at its
/// first separator again; the separator is outside the alphabet of both parts.
/// </summary>
public static class PluginExternalId
{
    /// <param name="externalId">The stored external id</param>
    public static (string Id, string? Conversation) Split(string externalId)
    {
        var separator = externalId.IndexOf(PluginMessage.KeySeparator);
        return separator < 0 ? (externalId, null) : (externalId[(separator + 1)..], externalId[..separator]);
    }
}
