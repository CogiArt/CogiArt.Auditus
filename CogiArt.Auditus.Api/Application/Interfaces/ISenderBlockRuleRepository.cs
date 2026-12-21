// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the owner's sender block rules.
/// </summary>
public interface ISenderBlockRuleRepository
{
    /// <summary>Every rule, newest first.</summary>
    Task<IReadOnlyList<SenderBlockRule>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new rule and, in the same transaction, removes the narrower rules it covers, adding their hits to it (the latest hit
    /// time wins). The given rule carries the merged hits afterwards.
    /// </summary>
    /// <param name="rule">The new rule</param>
    /// <param name="mergedIds">The narrower rules to merge into it; a rule removed meanwhile is ignored</param>
    /// <returns>How many rules were merged</returns>
    Task<int> AddAsync(SenderBlockRule rule, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the subject phrase of one rule (null removes it) and, in the same transaction, merges the narrower rules it now covers
    /// into it like <see cref="AddAsync"/>.
    /// </summary>
    /// <returns>How many rules were merged; null when there is no such rule (nothing is changed then)</returns>
    Task<int?> UpdateSubjectPhraseAsync(
        Guid id, string? subjectPhrase, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken);

    /// <summary>Merges the given narrower rules into the kept rule in one transaction, like <see cref="AddAsync"/>.</summary>
    /// <returns>How many rules were merged; 0 when the kept rule no longer exists (nothing is changed then)</returns>
    Task<int> MergeAsync(Guid keptId, IReadOnlyCollection<Guid> mergedIds, CancellationToken cancellationToken);

    /// <summary>Removes one rule; false when there is no such rule.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Counts one held-back message on the rule in one atomic statement; a rule removed meanwhile is ignored.</summary>
    Task RecordHitAsync(Guid id, DateTime hitUtc, CancellationToken cancellationToken);
}
