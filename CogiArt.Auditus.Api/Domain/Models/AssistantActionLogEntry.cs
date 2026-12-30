// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// One row of the action log (the assistant's actions and saved settings): what ran, from where, how it ended, which notes it actually changed and the value
/// before and after, all from the fixed domain of the kind (never note text, never model text, never a topic). Kept for the audit
/// retention time, not deleted with the assistant history. An entry that was undone names the entry of its undo.
/// </summary>
public class AssistantActionLogEntry
{
    public Guid Id { get; set; }

    public DateTime CreatedUtc { get; set; }

    public AssistantActionKind Kind { get; set; }

    public AssistantActionOrigin Origin { get; set; }

    public AssistantActionOutcome Outcome { get; set; }

    public short TargetCount { get; set; }

    public Guid[] TargetIds { get; set; } = [];

    [MaxLength(FieldLimits.AssistantActionValueLength)]
    public string? BeforeValue { get; set; }

    [MaxLength(FieldLimits.AssistantActionValueLength)]
    public string? AfterValue { get; set; }

    public Guid? UndoneBy { get; set; }
}
