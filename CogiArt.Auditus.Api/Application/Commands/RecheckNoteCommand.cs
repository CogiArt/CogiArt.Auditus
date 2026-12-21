// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Asks the mailbox of one mail note again, right away, whether the owner read, answered, moved or deleted its mail (the owner came
/// back to Auditus after opening it). A command because it stores what the mailbox says.
/// </summary>
/// <param name="MessageRefId">The message reference id of the note</param>
public sealed record RecheckNoteCommand(Guid MessageRefId) : IRequest<RecheckNoteOutcome>;
