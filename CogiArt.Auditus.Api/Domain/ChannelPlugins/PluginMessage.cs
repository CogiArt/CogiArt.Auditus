// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// One validated and cleaned message of a plugin. <see cref="Notification"/> carries the stored key (<see cref="Key"/>) as its id and
/// the plugin's message id as its item id. The string form shows the kind only.
/// </summary>
/// <param name="Id">The plugin's message id</param>
/// <param name="Conversation">The conversation id, or null</param>
/// <param name="Notification">The message in the shape of every network source</param>
public sealed record PluginMessage(string Id, string? Conversation, AddressedNotification Notification)
{
    public const char KeySeparator = '|';

    /// <summary>
    /// The stored key: the id, or <c>conversation|id</c>.
    /// </summary>
    public string Key => KeyOf(Id, Conversation);

    /// <summary>
    /// The stored key of an id and a conversation.
    /// </summary>
    /// <param name="id">The message id</param>
    /// <param name="conversation">The conversation id, or null</param>
    public static string KeyOf(string id, string? conversation) => conversation is null ? id : conversation + KeySeparator + id;

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Notification.Kind)).Append(" = ").Append(Notification.Kind);
        return true;
    }
}
