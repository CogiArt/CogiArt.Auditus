// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// The outcome of storing a channel plugin package: installed as a new plugin, updated in place, or refused because the stored plugin
/// is not the one the caller expected (installed meanwhile, changed meanwhile, or removed meanwhile), or an update refused because it
/// would drop or retype a field that the plugin's accounts use.
/// </summary>
public enum ChannelPluginSaveResult
{
    Installed = 0,
    Updated = 1,
    Conflict = 2,
    FieldInUse = 3,
}
