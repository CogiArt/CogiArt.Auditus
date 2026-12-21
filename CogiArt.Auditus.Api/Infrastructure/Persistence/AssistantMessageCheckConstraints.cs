// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The rule the database keeps on a stored assistant message: its content is at most <see cref="AssistantDefaults.MaxStoredChars"/>
/// characters long.
/// </summary>
public static class AssistantMessageCheckConstraints
{
    public const string ContentLengthName = "ck_assistant_message_content_length";

    public static string ContentLength { get; } = $"char_length(content) <= {AssistantDefaults.MaxStoredChars}";
}
