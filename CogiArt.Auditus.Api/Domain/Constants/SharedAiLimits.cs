// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>Times of the choice of the other app's model.</summary>
public static class SharedAiLimits
{
    /// <summary>Before the model is used, an older successful check is made again.</summary>
    public const int RecheckAfterMinutes = 5;

    /// <summary>After a check that changed nothing and confirmed nothing, the next one waits this long.</summary>
    public const int RetryAfterSeconds = 60;
}
