// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed class MailboxProposalInput
{
    [Required]
    [MaxLength(FieldLimits.NameLength)]
    [RegularExpression(MailboxAddressRules.Pattern)]
    public string Address { get; set; } = string.Empty;
}
