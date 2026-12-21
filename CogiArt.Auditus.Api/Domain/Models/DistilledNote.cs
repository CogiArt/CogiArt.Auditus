// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

public sealed record DistilledNote(
    string Topic,
    string Gist,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    string Reason,
    string Language,
    NoteKind Kind,
    string? Briefing = null);
