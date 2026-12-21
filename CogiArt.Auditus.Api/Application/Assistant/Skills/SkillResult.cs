// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Auditus.Api.Application.Assistant.Skills;

/// <summary>
/// The outcome of one skill call.
/// </summary>
/// <remarks>The string form shows the flags only: the data carries note text, the error code is addressed to the model.</remarks>
/// <param name="Success">True when the skill ran and produced data</param>
/// <param name="Data">The result object; its string values are processed field by field before the model sees them</param>
/// <param name="ErrorCode">A short code addressed to the model when the skill did not succeed; never an exception message</param>
/// <param name="ContainsExternalContent">True when the data carries text authored outside this system (note texts, sender names, subjects)</param>
/// <param name="IsAuditusAuthored">True when the data was written by Auditus itself (knowledge nuggets) and must not pass the pseudonym dictionary</param>
public sealed record SkillResult(
    bool Success,
    object? Data,
    string? ErrorCode,
    bool ContainsExternalContent,
    bool IsAuditusAuthored)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    public static SkillResult Ok(object? data, bool containsExternalContent = false, bool isAuditusAuthored = false) =>
        new(true, data, null, containsExternalContent, isAuditusAuthored);

    public static SkillResult Failure(string errorCode) =>
        new(false, null, errorCode, false, false);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Success)).Append(Assignment).Append(Success).Append(Separator);
        builder.Append(nameof(ContainsExternalContent)).Append(Assignment).Append(ContainsExternalContent).Append(Separator);
        builder.Append(nameof(IsAuditusAuthored)).Append(Assignment).Append(IsAuditusAuthored);
        return true;
    }
}
