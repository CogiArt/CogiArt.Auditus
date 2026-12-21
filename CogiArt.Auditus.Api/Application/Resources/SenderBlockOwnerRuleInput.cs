// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// A new sender block rule that the owner types in on the settings page, without a mail note.
/// </summary>
/// <param name="Sender">The sender address, or with <see cref="WholeDomain"/> the domain (an address then gives its domain), at most
/// <see cref="SenderBlockLimits.MaxSenderLength"/> characters</param>
/// <param name="SubjectPhrase">Optional word or phrase the subject must contain, at most
/// <see cref="SenderBlockLimits.MaxSubjectPhraseLength"/> characters; null or blank is none</param>
/// <param name="WholeDomain">True holds back every address of the domain instead of the one address</param>
public sealed class SenderBlockOwnerRuleInput
{
    [Required]
    [MaxLength(SenderBlockLimits.MaxSenderLength)]
    public string? Sender { get; set; }

    [MaxLength(SenderBlockLimits.MaxSubjectPhraseLength)]
    public string? SubjectPhrase { get; set; }

    public bool WholeDomain { get; set; }
}
