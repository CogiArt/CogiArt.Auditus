// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The translated texts of one language from <c>i18n/&lt;lang&gt;.json</c>; a missing text falls back to the manifest.
/// </summary>
/// <param name="Name">The translated name, or null</param>
/// <param name="Description">The translated description, or null</param>
/// <param name="Labels">Translated field labels by field key</param>
/// <param name="Helps">Translated field helps by field key</param>
public sealed record PluginTexts(
    string? Name, string? Description, IReadOnlyDictionary<string, string> Labels, IReadOnlyDictionary<string, string> Helps);
