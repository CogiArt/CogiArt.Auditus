// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Checks the shape of a plugin script when its package is read.
/// </summary>
public interface IPluginScriptCheck
{
    /// <summary>
    /// True when the script may be installed; false refuses the package as <see cref="PluginPackageRefusal.ScriptInvalid"/>.
    /// </summary>
    /// <param name="script">The text of <c>plugin.js</c></param>
    bool IsAccepted(string script);
}
