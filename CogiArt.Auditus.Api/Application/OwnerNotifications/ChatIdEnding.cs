// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Application.OwnerNotifications;

/// <summary>
/// The only way a chat number is shown to the owner: its last digits, never the whole number.
/// </summary>
public static class ChatIdEnding
{
    /// <param name="chatId">The chat number</param>
    public static string Of(long chatId)
    {
        var digits = new string(chatId.ToString(System.Globalization.CultureInfo.InvariantCulture).Where(char.IsDigit).ToArray());
        return digits.Length <= OwnerNotificationRules.ChatIdEndingDigits ? digits : digits[^OwnerNotificationRules.ChatIdEndingDigits..];
    }
}
