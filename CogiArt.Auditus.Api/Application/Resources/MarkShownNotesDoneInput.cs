// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Validation;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// Body of "mark all shown done": the filters and tab of the list as shown, the number of notes the UI showed for them (the count of
/// the tab over all pages), the list time the counts answered with (<c>listedAtUtc</c>, sent back unchanged) and the digest of that tab
/// from the same counts answer (<c>digest</c>), so that a list that changed meanwhile, also one whose size stayed the same, is never
/// marked blindly and a note created after the counts is never marked at all.
/// </summary>
public sealed class MarkShownNotesDoneInput
{
    [Required]
    public NoteBulkSelection? Filter { get; set; }

    [Required]
    [Range(NoteStateLimits.MinBulkDoneCount, NoteStateLimits.MaxBulkDoneCount)]
    public int? Count { get; set; }

    [Required]
    [ListedInstant]
    public string? ListedAtUtc { get; set; }

    [Required]
    [RegularExpression(NoteStateLimits.DigestPattern)]
    public string? Digest { get; set; }
}
