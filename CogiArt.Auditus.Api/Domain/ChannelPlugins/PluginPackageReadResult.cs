// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The outcome of reading a package: the package, or the refusal.
/// </summary>
/// <param name="Package">The package when it was accepted</param>
/// <param name="Refusal">The refusal otherwise</param>
public sealed record PluginPackageReadResult(ChannelPluginPackage? Package, PluginPackageRefusal? Refusal)
{
    [MemberNotNullWhen(true, nameof(Package))]
    public bool IsOk => Package is not null;

    public static PluginPackageReadResult Ok(ChannelPluginPackage package) => new(package, null);

    public static PluginPackageReadResult Refused(PluginPackageRefusal refusal) => new(null, refusal);
}
