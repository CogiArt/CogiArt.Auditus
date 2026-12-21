// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The check of the first passkey of the setup: either the refusal or the passkey to store with the owner.
/// </summary>
/// <param name="Refusal">Why the passkey was not accepted; null when it was</param>
/// <param name="Passkey">The accepted passkey, not stored yet; null when refused</param>
public sealed record SetupPasskeyVerdict(SetupOwnerResult? Refusal, OwnerPasskey? Passkey);
