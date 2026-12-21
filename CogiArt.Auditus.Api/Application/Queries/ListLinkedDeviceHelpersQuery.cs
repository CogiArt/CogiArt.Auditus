// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists whether the helper of each network can run.
/// </summary>
public sealed record ListLinkedDeviceHelpersQuery : IRequest<IReadOnlyList<LinkedDeviceHelperInfo>>;
