// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The library's emergency links of this app, with one step between the claim of a link and the session the app opens for it.
/// </summary>
/// <param name="inner">The library's own repository</param>
/// <param name="interruption">The step</param>
internal sealed class InterruptedClaimRepository(IEmergencyLinkAppRepository inner, ClaimInterruption interruption)
    : IEmergencyLinkAppRepository
{
    public async Task<bool> ClaimAsync(string valueHash, Guid sessionId, DateTime nowUtc)
    {
        var claimed = await inner.ClaimAsync(valueHash, sessionId, nowUtc);
        if (claimed && interruption.AfterClaim is { } step)
        {
            interruption.AfterClaim = null;
            await step();
        }

        return claimed;
    }

    public Task<bool> IsReadyAsync(CancellationToken cancellationToken) => inner.IsReadyAsync(cancellationToken);

    public Task AddAsync(EmergencyLink link) => inner.AddAsync(link);

    public Task<int> RevokeAllAsync(DateTime nowUtc) => inner.RevokeAllAsync(nowUtc);

    public Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken) => inner.ListUnseenAsync(cancellationToken);

    public Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc) => inner.MarkSeenAsync(id, seenUtc);

    public Task TidyAsync(DateTime nowUtc) => inner.TidyAsync(nowUtc);

    public Task ReleaseAsync(Guid sessionId, DateTime nowUtc) => inner.ReleaseAsync(sessionId, nowUtc);

    public Task<bool?> HoldsAsync(Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken) =>
        inner.HoldsAsync(sessionId, nowUtc, cancellationToken);

    public Task EndOthersAsync(Guid sessionId, DateTime nowUtc) => inner.EndOthersAsync(sessionId, nowUtc);

    public Task EndSessionAsync(Guid sessionId, DateTime nowUtc) => inner.EndSessionAsync(sessionId, nowUtc);

    public Task EndCreatedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc) => inner.EndCreatedUntilAsync(createdUntilUtc, nowUtc);
}
