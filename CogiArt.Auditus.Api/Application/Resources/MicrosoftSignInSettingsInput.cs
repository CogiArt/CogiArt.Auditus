// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The own Microsoft application id the owner enters under "Erweitert".
/// </summary>
public sealed class MicrosoftSignInSettingsInput
{
    [MaxLength(FieldLimits.MicrosoftClientIdLength)]
    public string? ClientId { get; set; }
}
