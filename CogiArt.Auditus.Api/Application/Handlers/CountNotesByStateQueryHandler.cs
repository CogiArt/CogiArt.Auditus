// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Counts the notes in each state under the list filters, up to the list time. The list time is read from
/// <see cref="TimeProvider"/> (UTC, whole milliseconds) before the repository opens its transaction, so it is never later than the
/// snapshot the counts read: a note created after it is in no count and can never be marked by a bulk that sends it back.
/// While the retention purge is on, notes whose 90 days are over at the list time are left out, as in the list.
/// </summary>
/// <param name="repository">Counts on one snapshot</param>
/// <param name="timeProvider">The list time</param>
/// <param name="options">The purge switch</param>
public sealed class CountNotesByStateQueryHandler(
    INoteStateRepository repository, TimeProvider timeProvider, IOptions<AuditusOptions> options)
    : IRequestHandler<CountNotesByStateQuery, NoteStateCounts>
{
    public Task<NoteStateCounts> Handle(CountNotesByStateQuery request, CancellationToken cancellationToken) =>
        repository.CountByStateAsync(
            request.Selection, ListedInstant.Now(timeProvider), cancellationToken, options.Value.NotePurgeEnabled);
}
