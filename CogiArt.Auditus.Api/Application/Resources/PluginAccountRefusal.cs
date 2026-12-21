// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of refused plugin account values: the key of the field to blame, or null; never a value.
/// </summary>
/// <param name="Field">The field key, or null</param>
public sealed record PluginAccountRefusal(string? Field);
