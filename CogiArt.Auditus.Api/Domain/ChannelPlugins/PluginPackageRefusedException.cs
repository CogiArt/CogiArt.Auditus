// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Ends the reading of a package with a fixed refusal; it never leaves the package and manifest readers. The message names the
/// refusal only, never content of the package.
/// </summary>
/// <param name="refusal">Why the package is refused</param>
internal sealed class PluginPackageRefusedException(PluginPackageRefusal refusal) : Exception(refusal.ToString())
{
    internal PluginPackageRefusal Refusal { get; } = refusal;
}
