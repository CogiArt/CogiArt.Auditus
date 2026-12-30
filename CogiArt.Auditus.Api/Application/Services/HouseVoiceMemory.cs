// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The voice last received from the other app, with the link it came over. Kept in memory only: after a start the own voice applies
/// until the other app has answered.
/// </summary>
public sealed class HouseVoiceMemory
{
    private volatile HouseVoiceHeld? _held;

    public HouseVoiceHeld? Held => _held;

    public void Keep(Guid linkId, string voice) => _held = new HouseVoiceHeld(linkId, voice);

    public void Clear() => _held = null;
}
