// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>Times of the choice of the other app's model.</summary>
public static class SharedAiLimits
{
    /// <summary>Before the model is used, an older successful check is made again.</summary>
    public const int RecheckAfterMinutes = 5;
}
