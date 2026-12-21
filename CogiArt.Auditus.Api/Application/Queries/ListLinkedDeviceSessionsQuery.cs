// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists what the supervisor knows about each linked-device account (memory only).
/// </summary>
public sealed record ListLinkedDeviceSessionsQuery : IRequest<IReadOnlyList<LinkedDeviceSessionSnapshot>>;
