// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One entry of the bulk list: the header data as stored, the pre-check state and the stored service verdict (null for an ordinary
/// mail).
/// </summary>
public sealed record BulkMessageItem(
    Guid MessageRefId,
    Guid SourceAccountId,
    string SourceAccountName,
    MessagePlatform Platform,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    bool PreChecked,
    bool Promoted,
    ChatContext? ChatContext = null,
    string? ServiceKey = null,
    ServiceAuthenticity? ServiceAuthenticity = null);
