// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>What the other app needs to take the sign-in over, read in one moment while the move runs.</summary>
/// <param name="Number">The number of the running move</param>
/// <param name="Owner">The owner row; its authenticator secret is still encrypted</param>
/// <param name="RecoveryCodes">Every recovery code, also the used ones</param>
public sealed record RunningOwnerMove(Guid Number, OwnerAccount Owner, IReadOnlyList<OwnerRecoveryCode> RecoveryCodes);
