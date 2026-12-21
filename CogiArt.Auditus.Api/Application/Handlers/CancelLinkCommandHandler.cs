// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Cancels a link through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class CancelLinkCommandHandler(LinkedDeviceLinking linking) : IRequestHandler<CancelLinkCommand, bool>
{
    public Task<bool> Handle(CancelLinkCommand request, CancellationToken cancellationToken) => linking.CancelAsync(request.LinkId);
}
