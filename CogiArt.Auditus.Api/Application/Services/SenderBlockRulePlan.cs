// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Where a new or changed sender block rule fits among the stored ones.
/// </summary>
/// <param name="Outcome">Saved when the rule may be stored; AlreadyExists for a twin; CoveredByRule when a broader rule covers it</param>
/// <param name="CoveringRule">The stored rule that already covers it; null unless the outcome is CoveredByRule</param>
/// <param name="Covered">The stored narrower rules it covers, merged into it when it is stored</param>
public sealed record SenderBlockRulePlan(
    SenderBlockWriteOutcome Outcome, SenderBlockRule? CoveringRule, IReadOnlyList<SenderBlockRule> Covered);
