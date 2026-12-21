// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Reads the list of approved private destinations, the deployment mode and whether the list is locked.
/// </summary>
public sealed record GetPrivateDestinationsQuery : IRequest<PrivateDestinationsSummary>;
