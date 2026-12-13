// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The UI language the owner chose in the profile, or the one the web UI shows when the server holds none yet.
/// </summary>
/// <param name="Language">One of the UI languages</param>
public sealed class OwnerUiLanguageInput
{
    [Required]
    [MaxLength(FieldLimits.UiLanguageLength)]
    public string? Language { get; set; }
}
