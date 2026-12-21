// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Mail;

/// <summary>
/// Outcome of looking up one stored message in an opened folder.
/// </summary>
/// <param name="Fetch">What was found</param>
/// <param name="UnreadableErrorType">Type name of the exception that made the message unreadable, or null</param>
internal sealed record ImapStoredLookupResult(StoredMessageFetch Fetch, string? UnreadableErrorType = null);
