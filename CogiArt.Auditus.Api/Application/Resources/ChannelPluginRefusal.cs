// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of a refused package: the word of the reason (<c>PluginPackageRefusalWords</c>), never text of the package.
/// </summary>
/// <param name="Reason">The refusal word</param>
public sealed record ChannelPluginRefusal(string Reason);
