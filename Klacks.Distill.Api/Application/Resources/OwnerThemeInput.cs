// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The colour theme the owner chose in the profile.
/// </summary>
/// <param name="Theme">One of the colour themes of the web UI</param>
public sealed class OwnerThemeInput
{
    [Required]
    [MaxLength(FieldLimits.UiThemeLength)]
    public string? Theme { get; set; }
}
