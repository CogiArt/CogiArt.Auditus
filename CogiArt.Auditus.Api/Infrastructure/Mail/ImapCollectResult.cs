// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Mail;

/// <summary>
/// Outcome of fetching a list of messages one by one.
/// </summary>
/// <param name="Messages">The messages read before the first unreadable one, in the order requested</param>
/// <param name="UnreadableUid">UID of the first message that could not be read, or null</param>
/// <param name="UnreadableErrorType">Type name of the exception that made it unreadable, or null</param>
internal sealed record ImapCollectResult(
    IReadOnlyList<SourceMessage> Messages, long? UnreadableUid, string? UnreadableErrorType);
