// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Tells whether a stored model is switched off now, so switching it on changes it.
/// </summary>
/// <param name="ModelId">The model</param>
public sealed record ModelWouldBeSwitchedOnQuery(string ModelId) : IRequest<bool>;
