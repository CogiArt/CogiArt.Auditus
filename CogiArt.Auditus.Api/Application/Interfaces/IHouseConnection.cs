// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>Asks the app that is to handle the sign-in whether the connection to it stands; changes nothing.</summary>
public interface IHouseConnection
{
    Task<HouseConnectionState> AskAsync(CancellationToken cancellationToken);
}
