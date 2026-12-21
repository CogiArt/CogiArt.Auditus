// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Closes the guide with "later": the open kinds stay, and the next full greeting reminds of them.
/// </summary>
/// <param name="guides">Stores the state</param>
/// <param name="clock">The time of the change</param>
public sealed class PostponeChannelSetupCommandHandler(IChannelSetupRepository guides, IAuditusClock clock)
    : IRequestHandler<PostponeChannelSetupCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(PostponeChannelSetupCommand request, CancellationToken cancellationToken)
    {
        await guides.SetStateAsync(ChannelSetupState.Postponed, clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
