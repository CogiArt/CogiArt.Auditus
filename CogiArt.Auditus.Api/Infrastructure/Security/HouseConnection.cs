// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>Reads the connection and asks the other app through the library's pairing.</summary>
/// <param name="pairing">The connection to the other app</param>
public sealed class HouseConnection(AppLinkPairingService pairing) : IHouseConnection
{
    public async Task<HouseConnectionState> AskAsync(CancellationToken cancellationToken) =>
        await pairing.IsPairedAsync(cancellationToken)
            ? new HouseConnectionState(IsPaired: true, AnswerOf(await pairing.AskNowAsync(cancellationToken)))
            : new HouseConnectionState(IsPaired: false, HouseAnswer.None);

    private static HouseAnswer AnswerOf(AppLinkHouseAnswer answer) => answer switch
    {
        AppLinkHouseAnswer.Holds => HouseAnswer.Holds,
        AppLinkHouseAnswer.Ended => HouseAnswer.Ended,
        AppLinkHouseAnswer.Unreachable => HouseAnswer.Unreachable,
        _ => HouseAnswer.None,
    };
}
