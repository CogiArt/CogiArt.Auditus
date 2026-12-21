// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Answers the helper list from the supervisor.
/// </summary>
/// <param name="helpers">The supervisor</param>
public sealed class ListLinkedDeviceHelpersQueryHandler(ILinkedDeviceHelpers helpers)
    : IRequestHandler<ListLinkedDeviceHelpersQuery, IReadOnlyList<LinkedDeviceHelperInfo>>
{
    public Task<IReadOnlyList<LinkedDeviceHelperInfo>> Handle(ListLinkedDeviceHelpersQuery request, CancellationToken cancellationToken) =>
        helpers.ListHelpersAsync(cancellationToken);
}
