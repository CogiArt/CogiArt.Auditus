// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// A new user token for an existing Slack account; the same rules as on create.
/// </summary>
public sealed class SlackTokenInput
{
    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    [RegularExpression(SlackTokenRules.UserTokenPattern)]
    public string UserToken { get; set; } = string.Empty;
}
