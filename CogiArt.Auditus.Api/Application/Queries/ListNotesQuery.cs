// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for one page of notes, filtered and ordered by the filter.
/// </summary>
/// <param name="Filter">Filters, sort order and page</param>
public sealed record ListNotesQuery(NoteListFilter Filter) : IRequest<PagedList<NoteListItem>>;
