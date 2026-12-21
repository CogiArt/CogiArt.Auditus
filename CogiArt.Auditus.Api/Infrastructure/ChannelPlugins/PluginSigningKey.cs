// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The publisher key of channel plugins compiled into the Api (<c>deploy/auditus-plugin-signing.pub</c>, base64 SubjectPublicKeyInfo).
/// An empty file means Auditus has no key, so no package counts as signed.
/// </summary>
public static class PluginSigningKey
{
    public const string ResourceName = "CogiArt.Auditus.Api.auditus-plugin-signing.pub";

    /// <summary>
    /// The compiled-in key, or null when the resource is missing or empty.
    /// </summary>
    public static byte[]? Embedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().Trim();
        return text.Length == 0 ? null : Convert.FromBase64String(text);
    }
}
