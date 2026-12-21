// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Runs at every start and removes stored sender block rules that a broader stored rule already covers
/// (<see cref="SenderBlockCoverage"/>), adding their hits to the rule that stays; of two rules that say the same, the older one stays
/// (then the smaller id). Idempotent: with no covered rule it changes nothing. Rules written before the cover check existed are the
/// only ones it can find. A failure is logged and does not stop the start.
/// </summary>
/// <param name="rules">Stores the rules</param>
/// <param name="logger">Logs how many rules were merged, never a sender</param>
public sealed class SenderBlockRuleCleanup(ISenderBlockRuleRepository rules, ILogger<SenderBlockRuleCleanup> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await MergeCoveredAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("The covered sender block rules could not be merged ({ExceptionType})", exception.GetType().Name);
        }
    }

    private async Task MergeCoveredAsync(CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        var kept = existing.Where(rule => !existing.Any(other => Dominates(other, rule))).ToList();
        var merges = existing
            .Where(rule => !kept.Contains(rule))
            .GroupBy(rule => kept.First(keeper => SenderBlockCoverage.Covers(keeper, rule)).Id)
            .ToList();

        var merged = 0;
        foreach (var merge in merges)
        {
            merged += await rules.MergeAsync(merge.Key, merge.Select(rule => rule.Id).ToList(), cancellationToken);
        }

        if (merged > 0)
        {
            logger.LogInformation("Merged {Count} sender block rules that a broader rule already covered", merged);
        }
    }

    private static bool Dominates(SenderBlockRule broader, SenderBlockRule narrower) =>
        broader.Id != narrower.Id
        && SenderBlockCoverage.Covers(broader, narrower)
        && (!SenderBlockCoverage.Covers(narrower, broader) || IsOlder(broader, narrower));

    private static bool IsOlder(SenderBlockRule first, SenderBlockRule second) =>
        first.CreatedUtc != second.CreatedUtc ? first.CreatedUtc < second.CreatedUtc : first.Id.CompareTo(second.Id) < 0;
}
