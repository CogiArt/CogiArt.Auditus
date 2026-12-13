// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The display preferences of one owner in <c>owner_preference</c>, keyed by the owner's row so that a later installation with several
/// members keeps one row per member; removing the owner removes them. A null value means "not stored yet": the web UI then sends the
/// value it shows. <see cref="Theme"/> is one of <see cref="UiThemes.All"/>, <see cref="UiLanguage"/> one of <see cref="UiLanguages.All"/>.
/// </summary>
public class OwnerPreference
{
    public int OwnerId { get; set; }

    [MaxLength(FieldLimits.UiThemeLength)]
    public string? Theme { get; set; }

    [MaxLength(FieldLimits.UiLanguageLength)]
    public string? UiLanguage { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
