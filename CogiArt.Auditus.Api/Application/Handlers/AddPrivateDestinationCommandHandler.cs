// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Approves a private address or network. Only an address or a network is stored, never a host name; a public address is refused
/// (it needs no approval), and so is an address that can never be approved. The change takes effect at once: the row is written,
/// the held list is replaced, and the sign-in log gets a row, which also notifies the owner.
/// </summary>
/// <param name="repository">The stored entries</param>
/// <param name="approvals">The held list the connect guard reads</param>
/// <param name="deployment">The deployment mode; the list is changed in the internet mode only</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="time">The clock</param>
public sealed class AddPrivateDestinationCommandHandler(
    IApprovedPrivateDestinationRepository repository,
    ApprovedPrivateDestinations approvals,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
    TimeProvider time)
    : IRequestHandler<AddPrivateDestinationCommand, PrivateDestinationWriteResult>
{
    public Task<PrivateDestinationWriteResult> Handle(AddPrivateDestinationCommand request, CancellationToken cancellationToken) =>
        deployment.Value.IsInternet
            ? approvals.ChangeAsync(() => AddAsync(request, cancellationToken), cancellationToken)
            : Task.FromResult(new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotAvailableInLocalMode));

    private async Task<PrivateDestinationWriteResult> AddAsync(AddPrivateDestinationCommand request, CancellationToken cancellationToken)
    {
        if (!PrivateDestinationRule.TryParse(request.Input.Network, out var network))
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NetworkNotValid);
        }

        var destinationClass = approvals.ClassOf(network);
        if (destinationClass is PrivateDestinationClass.NotPrivate or PrivateDestinationClass.NeverApprovable)
        {
            return new PrivateDestinationWriteResult(destinationClass == PrivateDestinationClass.NotPrivate
                ? PrivateDestinationWriteOutcome.NetworkNotPrivate
                : PrivateDestinationWriteOutcome.NetworkNeverApprovable);
        }

        var existing = await repository.ListAsync(cancellationToken);
        approvals.Replace(existing);
        var canonical = network.ToString();
        var refused = PrivateDestinationInputRule.Check(
            destinationClass, canonical, request.Input.Port, request.Input.Note, existing, null, out var note);
        if (refused is { } outcome)
        {
            return new PrivateDestinationWriteResult(outcome);
        }

        if (existing.Count >= PrivateDestinationLimits.MaxEntries)
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.LimitReached);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var entry = new ApprovedPrivateDestination
        {
            Id = Guid.NewGuid(),
            Network = canonical,
            Port = request.Input.Port,
            Note = note,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        await repository.AddAsync(entry, CancellationToken.None);
        approvals.Replace([.. existing, entry]);
        await events.RecordAsync(
            SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.Saved, PrivateDestinationSummaries.Of(entry));
    }
}
