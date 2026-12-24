// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>The connection to the app that is to handle the sign-in.</summary>
/// <param name="IsPaired">Whether this installation is connected for the sign-in</param>
/// <param name="Answer">What the other side says about it</param>
public sealed record HouseConnectionState(bool IsPaired, HouseAnswer Answer)
{
    public bool Stands => IsPaired && Answer == HouseAnswer.Holds;
}
