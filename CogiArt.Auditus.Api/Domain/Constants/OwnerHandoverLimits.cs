// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// What the receiving app accepts in the message of a move: at most <see cref="MessageBytes"/> bytes and <see cref="RecoveryCodes"/>
/// recovery codes, no time more than <see cref="ClockAheadSeconds"/> seconds ahead, and a last authenticator step at most
/// <see cref="StepsAhead"/> ahead of the current one.
/// </summary>
public static class OwnerHandoverLimits
{
    public const int MessageBytes = 65536;
    public const int RecoveryCodes = 20;
    public const int ClockAheadSeconds = 60;
    public const int StepsAhead = 1;
}
