// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant;

/// <summary>
/// The rule on which gist of a note may go to a model: a model's summary, Auditus' own template sentence and a content label only.
/// A preview is the first characters of the other person's message and never goes. The list names the released kinds, so a kind added
/// later is withheld until it is named here.
/// </summary>
public static class AssistantGistRule
{
    public static IReadOnlyList<NoteGistKind> ReleasedKinds { get; } =
        Array.AsReadOnly([NoteGistKind.Summary, NoteGistKind.Template, NoteGistKind.ContentLabel]);

    public static bool IsReleased(NoteGistKind kind) => ReleasedKinds.Contains(kind);
}
