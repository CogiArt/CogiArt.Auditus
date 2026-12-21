// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The stored external id of a channel plugin account (design section 4): the first <see cref="LinkedDeviceMessageId.KeyLength"/>
/// Base32 characters of SHA-256 over the plugin id, the account host and the user id the plugin's check answered, each part prefixed
/// with its length so no two different triples give the same input. It has the fixed shape the check constraint and the unique index
/// need, whatever the user id of the channel looks like.
/// </summary>
public static class PluginAccountKey
{
    private const char LengthEnd = ':';

    /// <summary>True for a value of the shape <see cref="Of"/> gives: <see cref="LinkedDeviceMessageId.KeyLength"/> upper-case Base32 characters.</summary>
    public static bool IsKey([NotNullWhen(true)] string? value) => LinkedDeviceMessageId.IsKey(value);

    /// <param name="pluginId">The plugin id</param>
    /// <param name="host">The normalised host field value, empty without one</param>
    /// <param name="userId">The plain user id from the plugin's check</param>
    public static string Of(string pluginId, string host, string userId)
    {
        var input = new StringBuilder();
        foreach (var part in new[] { pluginId, host, userId })
        {
            input.Append(part.Length).Append(LengthEnd).Append(part);
        }

        return Base32.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(input.ToString())))[..LinkedDeviceMessageId.KeyLength];
    }
}
