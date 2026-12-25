// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.OwnerNotifications;

/// <summary>The two lines of a security notice in one language.</summary>
/// <param name="Line">What happened; <c>{0}</c> is the cleaned name, always in quotation marks, <c>{1}</c> the date and time</param>
/// <param name="Advice">What the owner can do</param>
public sealed record SecurityNoticeTemplate(string Line, string Advice)
{
    public override string ToString() => nameof(SecurityNoticeTemplate);
}
