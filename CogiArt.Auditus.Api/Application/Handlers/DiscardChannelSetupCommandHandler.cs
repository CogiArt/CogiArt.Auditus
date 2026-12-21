// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Cancels the guide: the unfinished choices are dropped and the guide ends, so no reminder follows and it never opens by itself
/// again until the owner starts it. Connected accounts and every other setting stay exactly as they are.
/// </summary>
/// <param name="guides">Stores the state and the choices</param>
/// <param name="clock">The time of the change</param>
public sealed class DiscardChannelSetupCommandHandler(IChannelSetupRepository guides, IAuditusClock clock)
    : IRequestHandler<DiscardChannelSetupCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(DiscardChannelSetupCommand request, CancellationToken cancellationToken)
    {
        await guides.DiscardAsync(clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
