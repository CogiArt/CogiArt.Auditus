// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Signs one device out from the device list: its session is revoked and fails on its next request. The sign-in log gets a row with the
/// ended session and the device and address of the request.
/// </summary>
/// <param name="sessions">Revokes the session</param>
/// <param name="time">The time of the revocation</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class RevokeOwnerSessionCommandHandler(
    IOwnerSessionRepository sessions, TimeProvider time, SignInEventRecorder events, ILogger<RevokeOwnerSessionCommandHandler> logger)
    : IRequestHandler<RevokeOwnerSessionCommand, bool>
{
    public async Task<bool> Handle(RevokeOwnerSessionCommand request, CancellationToken cancellationToken)
    {
        var revoked = await sessions.RevokeAsync(request.Id, time.GetUtcNow().UtcDateTime, cancellationToken);
        if (revoked)
        {
            logger.LogInformation("Owner session of one device ended from the device list");
            await events.RecordAsync(SignInEventKind.DeviceSignOut, SignInEventOutcome.Succeeded, null, request.Device, request.Id);
        }

        return revoked;
    }
}
