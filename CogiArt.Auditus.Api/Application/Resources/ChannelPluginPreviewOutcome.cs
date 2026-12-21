// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The preview of a package, or the word of the reason it is refused (<c>PluginPackageRefusalWords</c>).
/// </summary>
/// <param name="Preview">The preview when the package is acceptable</param>
/// <param name="Reason">The refusal word otherwise</param>
public sealed record ChannelPluginPreviewOutcome(ChannelPluginPreview? Preview, string? Reason);
