// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.OwnerNotifications;

/// <summary>
/// The fixed texts of one language. <c>{0}</c> is the count of the line (a number) or, in <see cref="OpenLink"/>, the link.
/// </summary>
/// <param name="Header">First line of every message, names Auditus</param>
/// <param name="DeadlineSoon">Line for notes with a deadline today or tomorrow, with the count</param>
/// <param name="SignInLost">Line for accounts that need a new sign-in, with the count</param>
/// <param name="FetchFailing">Line for fetches that fail for hours, with the count</param>
/// <param name="BudgetUsedUp">Line for the used-up daily token budget, without a placeholder</param>
/// <param name="OpenLink">Last line when a link base is set, with the link</param>
/// <param name="NoLink">Last line when no link base is set</param>
/// <param name="Test">The test message</param>
/// <param name="SharedAiPaused">Line for the paused AI access of the other app, without a placeholder</param>
public sealed record OwnerNotificationTemplateSet(
    string Header, string DeadlineSoon, string SignInLost, string FetchFailing, string BudgetUsedUp,
    string OpenLink, string NoLink, string Test, string SharedAiPaused)
{
    public override string ToString() => nameof(OwnerNotificationTemplateSet);
}
