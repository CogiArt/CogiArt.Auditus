// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The installed package of a plugin as a run needs it, or the fixed account error (<c>SourceAccountErrors</c>) why there is none.
/// </summary>
/// <param name="Package">The read package, or null</param>
/// <param name="Error">PluginMissing (not installed or switched off) or PluginFailed (the stored package no longer reads); null with a package</param>
public sealed record PluginRuntimeLoad(ChannelPluginPackage? Package, string? Error);
