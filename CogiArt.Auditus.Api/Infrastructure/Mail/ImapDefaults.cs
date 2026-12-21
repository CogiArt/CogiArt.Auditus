// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Mail;

/// <summary>
/// The limits and defaults of the IMAP reader. <see cref="MaxReasonTokenLength"/> is the length bound of a reason token that the
/// authentication facts reader keeps. <see cref="MaxRawBodyChars"/> cuts the body before its web addresses are stripped, so the work
/// stays bounded for a huge mail; <see cref="MaxBodyChars"/> is the final cut. <see cref="MaxTrashLookupsPerPass"/> bounds the trash searches by Message-ID of one pass.
/// </summary>
internal static class ImapDefaults
{
    internal const string InboxFolder = "INBOX";
    internal const int InitialBackfillDays = 7;
    internal const int MaxMessagesPerPass = 50;
    internal const int MaxBodyChars = 20_000;
    internal const int MaxRawBodyChars = MaxBodyChars * 2;
    internal const int ConnectionTestTimeoutSeconds = 20;
    internal const int MaxAuthenticationResultsFields = 20;
    internal const int MaxReasonTokenLength = 8;
    internal const int MaxTrashLookupsPerPass = 10;

    internal static readonly TimeSpan ConnectionTestTimeout = TimeSpan.FromSeconds(ConnectionTestTimeoutSeconds);
}
