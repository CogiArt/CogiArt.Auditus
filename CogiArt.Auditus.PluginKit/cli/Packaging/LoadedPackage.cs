// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// A package the server's own reader accepted, with the bytes it read and the file entries it holds.
/// </summary>
/// <param name="Package">The validated package</param>
/// <param name="Zip">The ZIP bytes the reader saw</param>
/// <param name="Entries">The file entries by name</param>
/// <param name="Warnings">What the person should know before trusting the result (a build that is out of date)</param>
public sealed record LoadedPackage(
    ChannelPluginPackage Package, byte[] Zip, IReadOnlyDictionary<string, byte[]> Entries, IReadOnlyList<string> Warnings);
