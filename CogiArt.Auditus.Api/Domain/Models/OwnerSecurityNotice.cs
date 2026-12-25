// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// One notice of the library about the shared sign-in, told to the owner as a security alert. The row keeps the id, so a repeated
/// notice is told once, and the name, which the ledger of the notifications does not hold.
/// </summary>
public class OwnerSecurityNotice
{
    public Guid Id { get; set; }

    public OwnerSecurityNoticeKind Kind { get; set; }

    [MaxLength(FieldLimits.SecurityNoticeNameLength)]
    public string Name { get; set; } = string.Empty;

    public DateTime OccurredUtc { get; set; }
}
