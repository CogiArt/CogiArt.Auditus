// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What an entry of the action log changed: by an assistant action, or by saving on a settings page (the briefing and the language of the
/// messages are written by that way only). The numbers are stored in the audit table and never change.
/// </summary>
public enum AssistantActionKind
{
    FetchNow = 1,
    NotesDone = 2,
    NotesKeptOpen = 3,
    DailyTokenLimit = 4,
    NoteLanguage = 5,
    SpokenReplies = 6,
    ReplyVoice = 7,
    AutomaticReading = 8,
    ReadingInterval = 9,
    BriefingSentence = 10,
    BriefingPause = 11,
    NotificationLanguage = 12,
}
