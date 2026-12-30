// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>A received voice.</summary>
/// <param name="LinkId">The link it came over</param>
/// <param name="Voice">The voice</param>
public sealed record HouseVoiceHeld(Guid LinkId, string Voice);
