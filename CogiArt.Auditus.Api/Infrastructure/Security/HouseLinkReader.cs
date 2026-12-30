// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>
/// The link to the other app that counts: an active one that root attested and that the sign-in has not seen revoked. Calls nothing out.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="marks">What the sign-in knows about a revoked link</param>
public sealed class HouseLinkReader(IAppLinkLinkedStore links, ISignInLinkedRepository marks)
{
    public async Task<AppLinkSource?> ReadAsync(CancellationToken cancellationToken) =>
        await links.ReadAsync(cancellationToken) is { State: AppLinkLinkState.Active } link && link.SameServerLinkId == link.LinkId
        && (await marks.ReadMarkAsync(cancellationToken))?.RevokedLinkId != link.LinkId
            ? link
            : null;
}
