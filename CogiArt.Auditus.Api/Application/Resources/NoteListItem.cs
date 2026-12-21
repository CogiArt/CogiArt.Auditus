// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One note of the note list as the API returns it. The string form shows every member except <see cref="OpenUrl"/>,
/// <see cref="ServiceEntryUrl"/> and <see cref="UnconfirmedServiceEntryUrl"/>, which are URLs: a Gmail search URL carries the mailbox address and the Message-ID.
/// <see cref="ServiceKey"/>, <see cref="ServiceName"/> and <see cref="ServiceAuthenticity"/> are the service verdict stored at capture
/// (null for an ordinary mail); a client shows the service as a label only for Verified and shows the warning for Failed.
/// <see cref="ServiceEntryUrl"/> is the fixed https entry page of the service, given only for Verified (like the name): a verified
/// service mail opens the service there, while <see cref="OpenUrl"/> stays the link to the mail. <see cref="ServiceEntryIsSecurityPage"/>
/// says that <see cref="ServiceEntryUrl"/> is the service's fixed security page, because the verified sender is one of its confirmed
/// security senders (a client labels the link as the security page). <see cref="Notice"/> is the stored
/// notice of a linked-device note (None otherwise). <see cref="FromMailbox"/> says that the note's account is a mailbox (also for
/// a LinkedIn or Reddit notification mail, whose platform is the service): only such a note offers a sender block rule.
/// <see cref="KnownServiceDomain"/> says that the sender's domain (or a parent domain) belongs to a recognised service, whatever the
/// verdict: such a domain is never hidden as a whole. <see cref="UnconfirmedServiceKey"/>, <see cref="UnconfirmedServiceName"/> and
/// <see cref="UnconfirmedServiceEntryUrl"/> name the service a mailbox mail only claims by its sender domain while no verdict proved
/// or refuted it (<see cref="ServiceAuthenticity"/> null): a client may offer that fixed entry page as a second, plainly labelled
/// command next to the mail, never as a label, never with a vault login; null for a Verified, a Failed, a chat or an ordinary note.
/// <see cref="PluginId"/>, <see cref="PluginName"/> (the untranslated manifest name) and <see cref="PluginOpenLinkHost"/> (the fixed
/// host of the plugin's open link, null when it opens on the account's own host or has none) are set only for a note of a channel plugin
/// account whose plugin is installed (the id also when it is not).
/// </summary>
public sealed record NoteListItem(
    Guid MessageRefId,
    Guid SourceAccountId,
    string SourceAccountName,
    MessagePlatform Platform,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string Topic,
    string Gist,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    NoteKind Kind,
    string Reason,
    NoteGistKind GistKind,
    ChatContext? ChatContext = null,
    bool WithoutAi = false,
    string? OpenUrl = null,
    bool SenderIsBot = false,
    NoteState State = NoteState.Open,
    NoteStateReason? StateReason = null,
    DateTime? DoneUtc = null,
    DateTime? KeptOpenUtc = null,
    SourceReadState SourceReadState = SourceReadState.Unknown,
    DateTime? SourceReadUtc = null,
    NoteOpenLinkKind? OpenLinkKind = null,
    NoteOpenVia? OpenVia = null,
    string? ServiceKey = null,
    string? ServiceName = null,
    ServiceAuthenticity? ServiceAuthenticity = null,
    NoteNotice Notice = NoteNotice.None,
    string? ServiceEntryUrl = null,
    bool FromMailbox = false,
    string? UnconfirmedServiceKey = null,
    string? UnconfirmedServiceName = null,
    string? UnconfirmedServiceEntryUrl = null,
    bool ServiceEntryIsSecurityPage = false,
    string? PluginId = null,
    string? PluginName = null,
    string? PluginOpenLinkHost = null)
{
    public bool KnownServiceDomain => SenderBlockMatcher.IsKnownServiceDomain(SenderAddress);

    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(MessageRefId)).Append(Assignment).Append(MessageRefId);
        Append(builder, nameof(SourceAccountId), SourceAccountId);
        Append(builder, nameof(SourceAccountName), SourceAccountName);
        Append(builder, nameof(Platform), Platform);
        Append(builder, nameof(SenderName), SenderName);
        Append(builder, nameof(SenderAddress), SenderAddress);
        Append(builder, nameof(Subject), Subject);
        Append(builder, nameof(ReceivedUtc), ReceivedUtc);
        Append(builder, nameof(Topic), Topic);
        Append(builder, nameof(Gist), Gist);
        Append(builder, nameof(ExpectedAction), ExpectedAction);
        Append(builder, nameof(Deadline), Deadline);
        Append(builder, nameof(Importance), Importance);
        Append(builder, nameof(Kind), Kind);
        Append(builder, nameof(Reason), Reason);
        Append(builder, nameof(GistKind), GistKind);
        Append(builder, nameof(ChatContext), ChatContext);
        Append(builder, nameof(WithoutAi), WithoutAi);
        Append(builder, nameof(SenderIsBot), SenderIsBot);
        Append(builder, nameof(State), State);
        Append(builder, nameof(StateReason), StateReason);
        Append(builder, nameof(DoneUtc), DoneUtc);
        Append(builder, nameof(KeptOpenUtc), KeptOpenUtc);
        Append(builder, nameof(SourceReadState), SourceReadState);
        Append(builder, nameof(SourceReadUtc), SourceReadUtc);
        Append(builder, nameof(OpenLinkKind), OpenLinkKind);
        Append(builder, nameof(OpenVia), OpenVia);
        Append(builder, nameof(ServiceKey), ServiceKey);
        Append(builder, nameof(ServiceName), ServiceName);
        Append(builder, nameof(ServiceAuthenticity), ServiceAuthenticity);
        Append(builder, nameof(Notice), Notice);
        Append(builder, nameof(FromMailbox), FromMailbox);
        Append(builder, nameof(KnownServiceDomain), KnownServiceDomain);
        Append(builder, nameof(UnconfirmedServiceKey), UnconfirmedServiceKey);
        Append(builder, nameof(UnconfirmedServiceName), UnconfirmedServiceName);
        Append(builder, nameof(ServiceEntryIsSecurityPage), ServiceEntryIsSecurityPage);
        Append(builder, nameof(PluginId), PluginId);
        Append(builder, nameof(PluginName), PluginName);
        Append(builder, nameof(PluginOpenLinkHost), PluginOpenLinkHost);
        return true;
    }

    private static void Append(StringBuilder builder, string name, object? value) =>
        builder.Append(MemberSeparator).Append(name).Append(Assignment).Append(value);
}
