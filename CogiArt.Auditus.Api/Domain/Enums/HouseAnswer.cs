// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>What the app that is to handle the sign-in says about the connection to it: not asked because there is none, it holds, it was
/// ended there, or no answer.</summary>
public enum HouseAnswer
{
    None,
    Holds,
    Ended,
    Unreachable,
}
