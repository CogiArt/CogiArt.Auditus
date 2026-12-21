// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Starts a re-link through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class StartRelinkCommandHandler(LinkedDeviceLinking linking) : IRequestHandler<StartRelinkCommand, StartLinkOutcome>
{
    public Task<StartLinkOutcome> Handle(StartRelinkCommand request, CancellationToken cancellationToken) =>
        linking.StartRelinkAsync(request.AccountId, request.Input, cancellationToken);
}
