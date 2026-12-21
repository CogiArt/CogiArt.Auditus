// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The answer to a stored sender block rule.
/// </summary>
/// <param name="Rule">The stored rule; null for a changed subject phrase</param>
/// <param name="MergedCount">How many narrower rules the stored rule covered and took over (they were removed, their hits added)</param>
public sealed record SenderBlockSavedResponse(SenderBlockRuleSummary? Rule, int MergedCount);
