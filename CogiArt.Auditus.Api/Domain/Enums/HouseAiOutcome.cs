// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>How a read of the other app's AI providers ended. <see cref="Unreachable"/> and <see cref="Unreadable"/> say nothing
/// about the link; the other failures do.</summary>
public enum HouseAiOutcome
{
    Content,
    NotPaired,
    Unreachable,
    Unreadable,
    Revoked,
    NotGranted,
}
