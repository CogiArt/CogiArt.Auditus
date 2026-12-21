// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Adds to a listed note the link that opens its message in the original application (only from <see cref="NoteLinkResolver.LinkFor"/>),
/// and for a Verified service mail the service's name and fixed entry page from <see cref="KnownServices"/>, or its fixed security
/// page when the stored sender address is exactly one of the service's confirmed security senders; a forged mail gets neither. A
/// mailbox mail whose sender domain only claims a service, with no verdict stored (unverifiable), gets that service as the
/// unconfirmed service: its key, name and fixed entry page from the table (never the security page), never anything from the mail. The one place for this,
/// used by the note list and by the recheck of one note.
/// </summary>
public static class NoteListItemLinks
{
    /// <param name="item">The note as the repository read it</param>
    /// <param name="source">The stored link source of the note, or null when it has none</param>
    /// <param name="links">Builds the open links per source kind</param>
    public static NoteListItem Apply(NoteListItem item, NoteLinkSource? source, NoteLinkResolver links)
    {
        var link = links.LinkFor(source);
        var service = item.ServiceAuthenticity == ServiceAuthenticity.Verified ? KnownServices.ByKey(item.ServiceKey) : null;
        var securityPage = service?.SecurityPage is { } page && page.IsFrom(item.SenderAddress) ? page : null;
        var unconfirmed = UnconfirmedServiceOf(item);
        return item with
        {
            OpenUrl = link?.Url, OpenLinkKind = link?.Kind, OpenVia = link?.Via,
            ServiceName = service?.DisplayName, ServiceEntryUrl = securityPage?.Url ?? service?.EntryUrl,
            ServiceEntryIsSecurityPage = securityPage is not null,
            UnconfirmedServiceKey = unconfirmed?.Key, UnconfirmedServiceName = unconfirmed?.DisplayName,
            UnconfirmedServiceEntryUrl = unconfirmed?.EntryUrl,
        };
    }

    private static KnownService? UnconfirmedServiceOf(NoteListItem item) =>
        item.ServiceAuthenticity is null && item.FromMailbox && item.ChatContext is null
            && SenderBlockMatcher.DomainOf(item.SenderAddress.Trim()) is { } domain
                ? ServiceDomainRule.Claimed([MailDomain.Normalize(domain)])
                : null;
}
