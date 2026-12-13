// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The owner's stored display preferences; a null value was not stored yet, and the web UI then sends the value it shows.
/// </summary>
/// <param name="Theme">One of the colour themes of the web UI, or null</param>
/// <param name="Language">One of the UI languages, or null</param>
public sealed record OwnerPreferencesSummary(string? Theme, string? Language);
