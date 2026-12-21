// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Removes one approved private destination. New connections to it are refused from then on: the row is deleted, the held list is
/// replaced, and the sign-in log gets a row, which also notifies the owner.
/// </summary>
/// <param name="repository">The stored entries</param>
/// <param name="approvals">The held list the connect guard reads</param>
/// <param name="deployment">The deployment mode; the list is changed in the internet mode only</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class DeletePrivateDestinationCommandHandler(
    IApprovedPrivateDestinationRepository repository,
    ApprovedPrivateDestinations approvals,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events)
    : IRequestHandler<DeletePrivateDestinationCommand, PrivateDestinationWriteResult>
{
    public Task<PrivateDestinationWriteResult> Handle(DeletePrivateDestinationCommand request, CancellationToken cancellationToken) =>
        deployment.Value.IsInternet
            ? approvals.ChangeAsync(() => DeleteAsync(request, cancellationToken), cancellationToken)
            : Task.FromResult(new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotAvailableInLocalMode));

    private async Task<PrivateDestinationWriteResult> DeleteAsync(DeletePrivateDestinationCommand request, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        approvals.Replace(existing);
        if (!await repository.DeleteAsync(request.Id, CancellationToken.None))
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotFound);
        }

        approvals.Replace(existing.Where(entry => entry.Id != request.Id));
        await events.RecordAsync(
            SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.Saved);
    }
}
