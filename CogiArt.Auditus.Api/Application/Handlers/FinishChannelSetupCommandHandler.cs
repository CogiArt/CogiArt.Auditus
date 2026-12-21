// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Ends the guide: no reminder follows until the owner starts it again.
/// </summary>
/// <param name="guides">Stores the state</param>
/// <param name="clock">The time of the change</param>
public sealed class FinishChannelSetupCommandHandler(IChannelSetupRepository guides, IAuditusClock clock)
    : IRequestHandler<FinishChannelSetupCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(FinishChannelSetupCommand request, CancellationToken cancellationToken)
    {
        await guides.SetStateAsync(ChannelSetupState.Finished, clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
