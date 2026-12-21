// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How a write of a sender block rule ended: saved, or why it was refused (CoveredByRule: a broader stored rule already holds back
/// every mail the rule would).
/// </summary>
public enum SenderBlockWriteOutcome
{
    Saved = 0,
    NotFound = 1,
    LimitReached = 2,
    NotAMailNote = 3,
    ForgedSender = 4,
    SenderNotValid = 5,
    AlreadyExists = 6,
    DomainOfKnownService = 7,
    CoveredByRule = 8,
}
