// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// One account field a plugin asks for. The value of a <see cref="PluginFieldType.Secret"/> field never reaches the script.
/// </summary>
/// <param name="Key">The field key, unique in the manifest</param>
/// <param name="Type">Host (at most one, checked by NetworkHostRule), text or secret</param>
/// <param name="Label">Plain-text label (manifest fallback)</param>
/// <param name="Help">Plain-text help, or null</param>
/// <param name="Required">True when the owner must fill it in</param>
/// <param name="MaxLength">The longest value, or null for the default</param>
public sealed record PluginField(string Key, PluginFieldType Type, string Label, string? Help, bool Required, int? MaxLength);
