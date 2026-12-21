// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Lets a stopped helper start again.
/// </summary>
/// <param name="helpers">The supervisor</param>
public sealed class RestartLinkedDeviceHelperCommandHandler(ILinkedDeviceHelpers helpers)
    : IRequestHandler<RestartLinkedDeviceHelperCommand, RestartHelperResult>
{
    public Task<RestartHelperResult> Handle(RestartLinkedDeviceHelperCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(helpers.Restart(request.AccountId));
}
