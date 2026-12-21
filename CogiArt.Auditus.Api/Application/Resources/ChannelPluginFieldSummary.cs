// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One account field of an installed plugin as the account form shows it, with label and help in the asked language.
/// </summary>
/// <param name="Key">The field key</param>
/// <param name="Type">host, text or secret</param>
/// <param name="Label">The label</param>
/// <param name="Help">The help text, or null</param>
/// <param name="Required">True when the owner must fill it in</param>
/// <param name="MaxLength">The longest value: the manifest's, else <see cref="Domain.ChannelPlugins.ChannelPluginLimits.MaxFieldValueChars"/></param>
public sealed record ChannelPluginFieldSummary(string Key, string Type, string Label, string? Help, bool Required, int MaxLength);
