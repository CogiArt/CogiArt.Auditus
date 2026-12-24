// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>This release cannot connect to an app that handles the sign-in yet, so there is never a connection and no move begins.</summary>
public sealed class NoHouseConnection : IHouseConnection
{
    public Task<HouseConnectionState> AskAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new HouseConnectionState(IsPaired: false, HouseAnswer.None));
}
