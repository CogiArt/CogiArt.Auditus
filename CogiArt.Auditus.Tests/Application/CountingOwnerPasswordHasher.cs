// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Tests.Application;

internal sealed class CountingOwnerPasswordHasher(IOwnerPasswordHasher inner) : IOwnerPasswordHasher
{
    internal int VerifyCount { get; private set; }

    public string Hash(string password) => inner.Hash(password);

    public OwnerPasswordCheck Verify(string passwordHash, string password)
    {
        VerifyCount++;
        return inner.Verify(passwordHash, password);
    }
}
