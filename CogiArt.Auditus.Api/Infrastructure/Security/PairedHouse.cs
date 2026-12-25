// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>Asks through the library's pairing.</summary>
/// <param name="pairing">The connection to the other app</param>
public sealed class PairedHouse(AppLinkPairingService pairing) : IPairedHouse
{
    public async Task<bool> ConfirmsAsync(CancellationToken cancellationToken) =>
        await pairing.IsPairedAsync(cancellationToken)
        && await pairing.AskNowAsync(cancellationToken) == AppLinkHouseAnswer.Holds;
}
