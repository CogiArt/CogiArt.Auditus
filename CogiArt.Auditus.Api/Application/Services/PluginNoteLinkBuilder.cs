// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The web link of a channel plugin message, built at read time from the open-link template its plugin was installed with
/// (<see cref="NoteLinkSource.PluginOpenLink"/>), the plugin's host field and the account's stored host, through
/// <see cref="PluginOpenLink"/>: https only, on the template's fixed host or the account's own host, with the message id and the
/// conversation id of the stored external id (<see cref="PluginExternalId"/>) percent-encoded. The template is checked again before it
/// is used, so a tampered row gives no link; a message of a plugin without a link, or of a removed plugin, gets none.
/// </summary>
public sealed class PluginNoteLinkBuilder : INoteLinkBuilder
{
    public SourceKind Kind => SourceKind.Plugin;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source)
    {
        if (source.PluginOpenLink is not { } template || source.ExternalId.Length == 0)
        {
            return null;
        }

        var hostField = source.PluginHostFieldKey is { } key ? new PluginField(key, PluginFieldType.Host, key, null, true, null) : null;
        if (!PluginOpenLink.IsValid(template, hostField))
        {
            return null;
        }

        var (id, conversation) = PluginExternalId.Split(source.ExternalId);
        return PluginOpenLink.Build(template, hostField, source.MailHost, id, conversation);
    }
}
