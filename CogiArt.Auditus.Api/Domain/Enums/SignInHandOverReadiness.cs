// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>Whether the sign-in may be handed over to another app for good.</summary>
public enum SignInHandOverReadiness
{
    Ready,

    /// <summary>This release opens no session with an emergency link, so an unreachable house would lock the owner out.</summary>
    NoEmergencyLink,

    /// <summary>Not connected on this server, or the house did not confirm the connection just now.</summary>
    HouseNotConfirmed,
}
