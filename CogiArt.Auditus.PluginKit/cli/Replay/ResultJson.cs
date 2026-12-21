// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Writes what the server's runner returned (after its output rules) in the shape of the recordings' <c>expect.result</c>.
/// </summary>
public static class ResultJson
{
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <param name="identity">The identity <c>check</c> returned</param>
    public static JsonNode Identity(PluginAccountIdentity identity) =>
        new JsonObject { ["userId"] = identity.UserId, ["userName"] = identity.UserName };

    /// <param name="message">A message the host kept</param>
    public static JsonNode Message(PluginMessage message)
    {
        var notification = message.Notification;
        var result = new JsonObject { ["id"] = message.Id };
        if (message.Conversation is not null)
        {
            result["conversation"] = message.Conversation;
        }

        result["kind"] = KindWord(notification.Kind);
        result["senderName"] = notification.SenderName;
        result["senderAddress"] = notification.SenderAddress;
        result["text"] = notification.Text;
        result["createdUtc"] = notification.CreatedUtc.ToString(TimeFormat, CultureInfo.InvariantCulture);
        result["isBot"] = notification.IsFromBot;
        return result;
    }

    /// <param name="result">What <c>read</c> returned after the host's rules</param>
    public static JsonNode Read(PluginReadResult result) => new JsonObject
    {
        ["messages"] = new JsonArray(result.Messages.Select(Message).ToArray()),
        ["state"] = result.State,
        ["complete"] = result.Complete,
    };

    private static string KindWord(NetworkNotificationKind kind) => kind switch
    {
        NetworkNotificationKind.Mention => "mention",
        NetworkNotificationKind.Reply => "reply",
        _ => "direct",
    };
}
