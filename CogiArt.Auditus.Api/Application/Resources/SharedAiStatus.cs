// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>Which AI access is used and where the voice is chosen, from what Auditus holds.</summary>
/// <param name="Paired">The link to the other app exists, so its providers can be looked at</param>
/// <param name="Locked">The IT lock on the provider settings is on: nothing can be taken over</param>
/// <param name="ConnectedApps">Another app takes its AI providers from this one</param>
/// <param name="Choice">The chosen model of the other app; null while the own providers are used</param>
/// <param name="VoiceAtHouse">The voice is chosen in the shared settings and applies here</param>
public sealed record SharedAiStatus(bool Paired, bool Locked, bool ConnectedApps, SharedAiChoice? Choice, bool VoiceAtHouse);
