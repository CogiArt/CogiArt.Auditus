// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The outcome of a change of the sender block rules and, when a rule was added, the stored rule.
/// </summary>
/// <param name="Outcome">How the change ended</param>
/// <param name="Rule">The stored rule; null unless a rule was added or changed</param>
/// <param name="CoveringRule">The owner's stored rule that already covers the refused one; null unless the outcome is CoveredByRule</param>
/// <param name="MergedCount">How many narrower rules were merged into the stored rule</param>
public sealed record SenderBlockWriteResult(
    SenderBlockWriteOutcome Outcome, SenderBlockRuleSummary? Rule = null, SenderBlockRuleSummary? CoveringRule = null, int MergedCount = 0);
