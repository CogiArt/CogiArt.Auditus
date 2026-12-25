// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Tests.Application;

internal sealed class InMemoryOwnerAccountRepository : IOwnerAccountRepository
{
    private readonly InMemoryOwnerSessionRepository sessions;

    internal InMemoryOwnerAccountRepository(InMemoryOwnerSessionRepository sessions)
    {
        this.sessions = sessions;
        sessions.StoredCredentialVersion = () => Owner?.CredentialVersion;
        sessions.StoredDoorOpen = () => Owner is not null && OwnDoor.IsOpen(Owner);
        sessions.StoredHandedOver = () => Owner?.OwnDoorMark == OwnDoorMarks.AtHouse;
        sessions.RaiseCredentialVersion = () =>
        {
            if (Owner is not null)
            {
                Owner.CredentialVersion++;
            }
        };
    }

    internal OwnerAccount? Owner { get; set; }

    internal List<OwnerRecoveryCode> RecoveryCodes { get; } = [];

    internal OwnerPasskey? FirstPasskey { get; private set; }

    internal int RehashCount { get; private set; }

    internal Action? BeforeRehash { get; set; }

    internal Action? BeforeCredentialWrite { get; set; }

    internal bool RefusesWrite()
    {
        BeforeCredentialWrite?.Invoke();
        return Owner is not null && !OwnDoor.IsOpen(Owner);
    }

    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Copy(Owner));

    public Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken) => TryAddAsync(owner, [], null, cancellationToken);

    public Task<bool> TryAddAsync(
        OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, OwnerPasskey? firstPasskey, CancellationToken cancellationToken)
    {
        if (Owner is not null)
        {
            return Task.FromResult(false);
        }

        if (owner.CredentialVersion == 0)
        {
            owner.CredentialVersion = Random.Shared.NextInt64(2, int.MaxValue);
        }

        Owner = Copy(owner);
        RecoveryCodes.AddRange(recoveryCodes);
        FirstPasskey = firstPasskey;
        return Task.FromResult(true);
    }

    public Task<bool> SavePasswordAsync(
        string passwordHash, DateTime changedUtc, Guid keptSessionId, long readCredentialVersion, CancellationToken cancellationToken)
    {
        if (RefusesWrite() || Owner is null)
        {
            return Task.FromResult(false);
        }

        Owner.PasswordHash = passwordHash;
        Owner.PasswordChangedUtc = changedUtc;
        Owner.CredentialVersion++;
        foreach (var session in sessions.Rows.Where(session => session.Id != keptSessionId && session.RevokedUtc is null))
        {
            session.RevokedUtc = changedUtc;
        }

        return Task.FromResult(true);
    }

    public Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken)
    {
        BeforeRehash?.Invoke();
        if (RefusesWrite() || Owner is null || Owner.PasswordHash != verifiedPasswordHash)
        {
            return Task.FromResult(false);
        }

        Owner.PasswordHash = passwordHash;
        RehashCount++;
        return Task.FromResult(true);
    }

    private static OwnerAccount? Copy(OwnerAccount? owner) => owner is null ? null : new OwnerAccount
    {
        Id = owner.Id,
        PasswordHash = owner.PasswordHash,
        CreatedUtc = owner.CreatedUtc,
        PasswordChangedUtc = owner.PasswordChangedUtc,
        CredentialVersion = owner.CredentialVersion,
        OwnDoorMark = owner.OwnDoorMark,
        ProtectedTotpSecret = owner.ProtectedTotpSecret,
        TotpLastStep = owner.TotpLastStep,
        TotpEnrolledUtc = owner.TotpEnrolledUtc,
    };
}
