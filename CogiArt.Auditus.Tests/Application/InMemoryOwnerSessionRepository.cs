// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The session store of the handler tests. <see cref="StoredCredentialVersion"/> and <see cref="RaiseCredentialVersion"/> stand in for the
/// owner row the database locks (<see cref="InMemoryOwnerAccountRepository"/> wires both); <see cref="BeforeAdd"/> runs once between the
/// check of a sign-in and its insert, so a test can make another change win that race. <see cref="Touches"/> counts the writes of the last use.
/// </summary>
internal sealed class InMemoryOwnerSessionRepository : IOwnerSessionRepository
{
    internal List<OwnerSession> Rows { get; } = [];

    internal Func<long?> StoredCredentialVersion { get; set; } = () => null;

    internal Action RaiseCredentialVersion { get; set; } = () => { };

    internal Func<bool> StoredDoorOpen { get; set; } = () => true;

    internal Func<bool> StoredHandedOver { get; set; } = () => false;

    internal Func<Task>? BeforeAdd { get; set; }

    internal Action? BeforeRenew { get; set; }

    internal int Touches { get; private set; }

    public async Task<bool> AddAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken)
    {
        if (BeforeAdd is { } before)
        {
            BeforeAdd = null;
            await before();
        }

        if (StoredCredentialVersion() != verifiedCredentialVersion || session.AuthMethod != OwnerAuthMethod.Passkey && !StoredDoorOpen())
        {
            return false;
        }

        return Store(session, maxActive, replacedSessionId);
    }

    public Task<bool> AddDerivedAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, CancellationToken cancellationToken) =>
        Task.FromResult(
            StoredCredentialVersion() == verifiedCredentialVersion && StoredHandedOver() && Store(session, maxActive, null));

    public Task<bool> AddEmergencyAsync(OwnerSession session, long verifiedCredentialVersion, CancellationToken cancellationToken)
    {
        if (StoredCredentialVersion() != verifiedCredentialVersion || !StoredHandedOver())
        {
            return Task.FromResult(false);
        }

        Rows.Add(session);
        return Task.FromResult(true);
    }

    public Task RevokeEmergencyAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        Rows.Where(row => row.Id == id && row.AuthMethod == OwnerAuthMethod.EmergencyLink && row.RevokedUtc is null).ToList()
            .ForEach(row => row.RevokedUtc = revokedUtc);
        return Task.CompletedTask;
    }

    public Task<bool> IsEmergencyAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Any(row => row.Id == id && row.AuthMethod == OwnerAuthMethod.EmergencyLink));

    private bool Store(OwnerSession session, int maxActive, Guid? replacedSessionId)
    {
        var active = Rows
            .Where(row => row.Id != replacedSessionId && row.IsActiveAt(session.CreatedUtc))
            .OrderBy(row => row.LastSeenUtc)
            .ThenBy(row => row.CreatedUtc)
            .ToList();
        var surplus = active.Count - (maxActive - 1);
        var evictable = active
            .Where(row => !session.RecoveryRestricted || row.RecoveryRestricted)
            .Where(row => session.AuthMethod != OwnerAuthMethod.House || row.AuthMethod == OwnerAuthMethod.House)
            .ToList();
        if (surplus > 0 && evictable.Count < surplus)
        {
            return false;
        }

        foreach (var replaced in Rows.Where(row => row.Id == replacedSessionId && row.IsActiveAt(session.CreatedUtc)))
        {
            replaced.RevokedUtc = session.CreatedUtc;
        }

        foreach (var evicted in evictable.Take(Math.Max(surplus, 0)))
        {
            evicted.RevokedUtc = session.CreatedUtc;
        }

        Rows.Add(session);
        return true;
    }

    public Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.FirstOrDefault(row => row.TokenHash == tokenHash && row.IsActiveAt(nowUtc)));

    public Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken)
    {
        var row = Rows.Single(candidate => candidate.Id == id);
        if (row.RevokedUtc is null && row.LastSeenUtc < seenBeforeUtc)
        {
            row.LastSeenUtc = seenUtc;
            row.IdleExpiresUtc = idleExpiresUtc;
            Touches++;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OwnerSession>>(Rows.Where(row => row.IsActiveAt(nowUtc)).OrderByDescending(row => row.LastSeenUtc).ToList());

    public Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var row = Rows.SingleOrDefault(candidate => candidate.Id == id && candidate.IsActiveAt(revokedUtc));
        if (row is null)
        {
            return Task.FromResult(false);
        }

        row.RevokedUtc = revokedUtc;
        return Task.FromResult(true);
    }

    public Task<int> EndDerivedOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken) =>
        Task.FromResult(End(row => row.AuthMethod == OwnerAuthMethod.House && row.CreatedUtc <= untilUtc, endedUtc));

    public Task<int> EndOwnOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken) =>
        Task.FromResult(End(row => row.AuthMethod != OwnerAuthMethod.House && row.CreatedUtc <= untilUtc, endedUtc));

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Any(row => row.Id == id && row.IsActiveAt(nowUtc)));

    public Task<bool> RevokeDerivedAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken) =>
        Task.FromResult(End(row => row.Id == id && row.AuthMethod == OwnerAuthMethod.House, revokedUtc) == 1);

    private int End(Func<OwnerSession, bool> which, DateTime endedUtc)
    {
        var ended = Rows.Where(row => row.IsActiveAt(endedUtc) && which(row)).ToList();
        ended.ForEach(row => row.RevokedUtc = endedUtc);
        return ended.Count;
    }

    public Task<bool> ConfirmByHouseAsync(Guid id, DateTime authenticatedUtc, CancellationToken cancellationToken)
    {
        var row = Rows.SingleOrDefault(candidate => candidate.Id == id && candidate.IsActiveAt(authenticatedUtc) && !candidate.RecoveryRestricted);
        if (row is not null)
        {
            row.AuthenticatedUtc = authenticatedUtc;
        }

        return Task.FromResult(row is not null);
    }

    public Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken)
    {
        BeforeRenew?.Invoke();
        var row = Rows.SingleOrDefault(candidate => candidate.Id == id && candidate.IsActiveAt(authenticatedUtc));
        if (row is null || !byPasskey && !StoredDoorOpen())
        {
            return Task.FromResult(false);
        }

        row.AuthenticatedUtc = authenticatedUtc;
        if (byPasskey)
        {
            row.PasskeyVerifiedUtc = authenticatedUtc;
        }

        return Task.FromResult(true);
    }

    public Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken)
    {
        RaiseCredentialVersion();
        var open = Rows.Where(row => row.RevokedUtc is null).ToList();
        open.ForEach(row => row.RevokedUtc = revokedUtc);
        return Task.FromResult(open.Count);
    }

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row =>
            row.RevokedUtc < cutoffUtc || row.IdleExpiresUtc < cutoffUtc || row.AbsoluteExpiresUtc < cutoffUtc));
}
