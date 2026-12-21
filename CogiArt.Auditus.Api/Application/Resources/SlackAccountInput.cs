// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Validation;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// What the user pastes to add a Slack account: an optional name in Auditus (empty = the workspace name), the user token of his
/// own Slack app (1 to 800 characters, starts with <c>xoxp-</c>, trimmed), the processing mode from the first pass on
/// (<see cref="SourceProcessingMode.Distill"/> by default, or <see cref="SourceProcessingMode.NotifyOnly"/>; any other value is
/// refused), whether notify-only notes show a text preview (default true, design Amendment A) and whether messages that bots and
/// apps address to the owner are read (default true), and optionally the icon (one of the allowed keys; absent or null = none). The token is a secret: never
/// logged or returned.
/// </summary>
public sealed class SlackAccountInput
{
    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    [EnumDataType(typeof(SourceProcessingMode))]
    public SourceProcessingMode ProcessingMode { get; set; } = SourceProcessingMode.Distill;

    public bool NotifyPreviewEnabled { get; set; } = true;

    public bool IncludeBotMessages { get; set; } = true;

    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    [RegularExpression(SlackTokenRules.UserTokenPattern)]
    public string UserToken { get; set; } = string.Empty;
}
