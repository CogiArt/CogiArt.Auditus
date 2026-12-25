// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// What happens once, right after an emergency link was claimed (<see cref="InterruptedClaimRepository"/>).
/// </summary>
internal sealed class ClaimInterruption
{
    public Func<Task>? AfterClaim { get; set; }
}
