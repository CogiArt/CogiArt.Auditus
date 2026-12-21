// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's sender block rules. Every write commits at once; a hit is counted with one UPDATE that adds one in the database,
/// so two passes never lose a count. Merging narrower rules into a broader one reads their hits, deletes them and adds the hits to the
/// broader rule inside one transaction (a hit counted on a merged rule between the read and the delete is the only count that can be
/// lost).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SenderBlockRuleRepository(AuditusDbContext context) : ISenderBlockRuleRepository
{
    public async Task<IReadOnlyList<SenderBlockRule>> ListAsync(CancellationToken cancellationToken) =>
        await context.SenderBlockRules.AsNoTracking()
            .OrderByDescending(rule => rule.CreatedUtc)
            .ThenBy(rule => rule.Id)
            .ToListAsync(cancellationToken);

    public async Task<int> AddAsync(SenderBlockRule rule, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var merged = await RemoveMergedAsync(mergedIds, cancellationToken);
        rule.HitCount += merged.Sum(hits => hits.HitCount);
        rule.LastHitUtc = Latest(rule.LastHitUtc, merged);
        context.SenderBlockRules.Add(rule);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(rule).State = EntityState.Detached;
        await transaction.CommitAsync(cancellationToken);
        return merged.Count;
    }

    public async Task<int?> UpdateSubjectPhraseAsync(
        Guid id, string? subjectPhrase, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await context.SenderBlockRules
            .Where(rule => rule.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(rule => rule.SubjectPhrase, subjectPhrase), cancellationToken);
        if (changed != 1)
        {
            return null;
        }

        var merged = await AbsorbAsync(id, mergedIds, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return merged;
    }

    public async Task<int> MergeAsync(Guid keptId, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.SenderBlockRules.AnyAsync(rule => rule.Id == keptId, cancellationToken))
        {
            return 0;
        }

        var merged = await AbsorbAsync(keptId, mergedIds, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return merged;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await context.SenderBlockRules.Where(rule => rule.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    public Task RecordHitAsync(Guid id, DateTime hitUtc, CancellationToken cancellationToken) =>
        context.SenderBlockRules
            .Where(rule => rule.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(rule => rule.HitCount, rule => rule.HitCount + 1)
                    .SetProperty(rule => rule.LastHitUtc, hitUtc),
                cancellationToken);

    private async Task<int> AbsorbAsync(Guid keptId, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken)
    {
        var merged = await RemoveMergedAsync(mergedIds.Where(mergedId => mergedId != keptId).ToList(), cancellationToken);
        if (merged.Count == 0)
        {
            return 0;
        }

        var addedHits = merged.Sum(hits => hits.HitCount);
        var latest = Latest(null, merged);
        await context.SenderBlockRules
            .Where(rule => rule.Id == keptId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(rule => rule.HitCount, rule => rule.HitCount + addedHits)
                    .SetProperty(
                        rule => rule.LastHitUtc,
                        rule => latest == null || (rule.LastHitUtc != null && rule.LastHitUtc >= latest) ? rule.LastHitUtc : latest),
                cancellationToken);
        return merged.Count;
    }

    private async Task<List<MergedHits>> RemoveMergedAsync(IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken)
    {
        if (mergedIds.Count == 0)
        {
            return [];
        }

        var merged = await context.SenderBlockRules.AsNoTracking()
            .Where(rule => mergedIds.Contains(rule.Id))
            .Select(rule => new MergedHits(rule.Id, rule.HitCount, rule.LastHitUtc))
            .ToListAsync(cancellationToken);
        var ids = merged.Select(hits => hits.Id).ToList();
        await context.SenderBlockRules.Where(rule => ids.Contains(rule.Id)).ExecuteDeleteAsync(cancellationToken);
        return merged;
    }

    private static DateTime? Latest(DateTime? current, IEnumerable<MergedHits> merged) =>
        merged.Select(hits => hits.LastHitUtc).Append(current).Max();
}
