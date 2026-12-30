// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant.Actions;

/// <summary>
/// Which actions run at once and which wait for the owner, per kind and direction (owner decision of 2026-12-02). Direct: fetch now,
/// a note no longer done, a note kept open; these only make a note more visible or read more mail. Everything else needs one
/// confirmation. Moving one direction to direct is one line here.
/// </summary>
public static class AssistantActionClassTable
{
    public static AssistantActionClass Of(AssistantActionKind kind, string? value) => kind switch
    {
        AssistantActionKind.FetchNow => AssistantActionClass.Direct,
        AssistantActionKind.NotesDone when value == AssistantActionDefaults.False => AssistantActionClass.Direct,
        AssistantActionKind.NotesKeptOpen when value == AssistantActionDefaults.True => AssistantActionClass.Direct,
        _ => AssistantActionClass.Confirm,
    };

    /// <summary>
    /// Whether a yes or an undo counts only on Auditus' own page: true for every change of a setting except the automatic reading, its
    /// interval and reading answers aloud. A kind not named here needs the own page.
    /// </summary>
    public static bool NeedsOwnPage(AssistantActionKind kind) =>
        kind is not (AssistantActionKind.FetchNow or AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen
            or AssistantActionKind.AutomaticReading or AssistantActionKind.ReadingInterval or AssistantActionKind.SpokenReplies);

    public static bool CanBeUndone(AssistantActionKind kind) =>
        kind is not (AssistantActionKind.FetchNow or AssistantActionKind.BriefingSentence or AssistantActionKind.BriefingPause
            or AssistantActionKind.NotificationLanguage);
}
