// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>Looks at what the other app offers. It asks that app and stores nothing.</summary>
public sealed record ViewSharedAiOfferQuery : IRequest<SharedAiOffer>;
