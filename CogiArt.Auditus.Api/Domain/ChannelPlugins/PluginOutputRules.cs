// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The host's rules on what a script returns (design section 3), applied to a plain JSON snapshot of the result. A message needs an id
/// and an optional conversation of the safe characters (together at most <see cref="ChannelPluginLimits.MaxMessageKeyChars"/>), a kind
/// <c>mention</c>, <c>reply</c> or <c>direct</c>, sender name and address, text and an ISO 8601 UTC <c>createdUtc</c> ending in <c>Z</c>; every
/// text is cleaned and cut with <see cref="TextSanitizer"/>. A malformed, duplicate, future or too old message is dropped and counted.
/// A read result needs a <c>messages</c> array of at most <see cref="ChannelPluginLimits.MaxOutputMessages"/>; a state over
/// <see cref="ChannelPluginLimits.MaxStateChars"/> characters or of another kind fails the run.
/// </summary>
public static partial class PluginOutputRules
{
    private const string MessagesProperty = "messages";
    private const string StateProperty = "state";
    private const string CompleteProperty = "complete";
    private const string IdProperty = "id";
    private const string ConversationProperty = "conversation";
    private const string KindProperty = "kind";
    private const string SenderNameProperty = "senderName";
    private const string SenderAddressProperty = "senderAddress";
    private const string TextProperty = "text";
    private const string CreatedProperty = "createdUtc";
    private const string BotProperty = "isBot";
    private const string UserIdProperty = "userId";
    private const string UserNameProperty = "userName";

    private static readonly IReadOnlyDictionary<string, NetworkNotificationKind> Kinds =
        new Dictionary<string, NetworkNotificationKind>(StringComparer.Ordinal)
        {
            ["mention"] = NetworkNotificationKind.Mention,
            ["reply"] = NetworkNotificationKind.Reply,
            ["direct"] = NetworkNotificationKind.DirectMessage,
        };

    /// <summary>
    /// The identity a <c>check</c> answered, or null when it is malformed.
    /// </summary>
    /// <param name="result">The snapshot of the result</param>
    public static PluginAccountIdentity? IdentityOf(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object
            || StringOf(result, UserIdProperty) is not { } userId
            || userId.Length > ChannelPluginLimits.MaxUserIdChars
            || !PluginManifestRules.IsSegmentValue(userId))
        {
            return null;
        }

        var userName = TextSanitizer.CleanName(StringOf(result, UserNameProperty), ChannelPluginLimits.MaxUserNameChars);
        return new PluginAccountIdentity(userId, userName.Length > 0 ? userName : userId);
    }

    /// <summary>
    /// The messages, state and completeness of a <c>read</c>; Failed when the result or its state is malformed.
    /// </summary>
    /// <param name="result">The snapshot of the result</param>
    /// <param name="sinceUtc">Older messages are dropped</param>
    /// <param name="nowUtc">The time of the run</param>
    /// <param name="maxMessages">The most messages kept; more are dropped and the result is marked incomplete</param>
    public static PluginReadResult ReadOf(JsonElement result, DateTime sinceUtc, DateTime nowUtc, int maxMessages)
    {
        if (result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty(MessagesProperty, out var list)
            || list.ValueKind != JsonValueKind.Array
            || list.GetArrayLength() > ChannelPluginLimits.MaxOutputMessages
            || !TryState(result, out var state)
            || !TryComplete(result, out var complete))
        {
            return PluginReadResult.Ended(PluginRunOutcome.Failed);
        }

        var messages = new List<PluginMessage>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var dropped = 0;
        foreach (var item in list.EnumerateArray())
        {
            if (MessageOf(item, nowUtc) is not { } message || message.Notification.CreatedUtc < sinceUtc || !keys.Add(message.Key))
            {
                dropped++;
            }
            else if (messages.Count >= maxMessages)
            {
                dropped++;
                complete = false;
            }
            else
            {
                messages.Add(message);
            }
        }

        return new PluginReadResult(PluginRunOutcome.Ok, messages, state, complete, dropped);
    }

    /// <summary>
    /// One message, cleaned, or null when it is malformed or lies in the future.
    /// </summary>
    /// <param name="item">The snapshot of the message</param>
    /// <param name="nowUtc">The time of the run</param>
    public static PluginMessage? MessageOf(JsonElement item, DateTime nowUtc)
    {
        if (item.ValueKind != JsonValueKind.Object
            || StringOf(item, IdProperty) is not { } id
            || !PluginManifestRules.IsSegmentValue(id)
            || !TryOptionalString(item, ConversationProperty, out var conversation)
            || (conversation is not null && !PluginManifestRules.IsSegmentValue(conversation))
            || id.Length + (conversation?.Length ?? 0) > ChannelPluginLimits.MaxMessageKeyChars
            || StringOf(item, KindProperty) is not { } kindWord
            || !Kinds.TryGetValue(kindWord, out var kind)
            || !TryOptionalString(item, SenderNameProperty, out var senderName)
            || !TryOptionalString(item, SenderAddressProperty, out var senderAddress)
            || !TryOptionalString(item, TextProperty, out var text)
            || CreatedOf(item) is not { } created
            || created > nowUtc.AddMinutes(ChannelPluginLimits.FutureToleranceMinutes)
            || !TryBot(item, out var isBot))
        {
            return null;
        }

        var notification = new AddressedNotification(
            PluginMessage.KeyOf(id, conversation),
            id,
            kind,
            TextSanitizer.CleanName(senderName, ChannelPluginLimits.MaxSenderNameChars),
            TextSanitizer.CleanName(senderAddress, ChannelPluginLimits.MaxSenderAddressChars),
            TextSanitizer.Clean(text, ChannelPluginLimits.MaxTextChars, allowLineBreaks: true).Trim(),
            created,
            isBot,
            null);
        return new PluginMessage(id, conversation, notification);
    }

    private static string? StringOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool TryOptionalString(JsonElement element, string name, out string? text)
    {
        text = null;
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return text is not null;
    }

    private static bool TryState(JsonElement result, out string? state)
    {
        return TryOptionalString(result, StateProperty, out state) && (state is null || state.Length <= ChannelPluginLimits.MaxStateChars);
    }

    private static bool TryComplete(JsonElement result, out bool complete)
    {
        complete = true;
        if (!result.TryGetProperty(CompleteProperty, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        complete = value.ValueKind == JsonValueKind.True;
        return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    private static bool TryBot(JsonElement item, out bool isBot)
    {
        isBot = false;
        if (!item.TryGetProperty(BotProperty, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        isBot = value.ValueKind == JsonValueKind.True;
        return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    private static DateTime? CreatedOf(JsonElement item) =>
        StringOf(item, CreatedProperty) is { } text
        && IsoWithZone().IsMatch(text)
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var created)
            ? created.UtcDateTime
            : null;

    [GeneratedRegex(@"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?Z\z", RegexOptions.CultureInvariant)]
    private static partial Regex IsoWithZone();
}
