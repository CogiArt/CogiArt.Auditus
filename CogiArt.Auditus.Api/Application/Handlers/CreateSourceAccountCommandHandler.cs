// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores a new IMAP source account. The name is cleaned by <see cref="AccountDisplayNameRule"/>; a name that is empty after cleaning
/// is refused before anything else. The password is encrypted before it reaches the repository. An account for a mailbox that
/// already has one (any kind, same host and same user name, compared without case and surrounding spaces) is refused, because two
/// accounts would read the same mail twice. The check and the write run under the application-wide mailbox creation lock, so two
/// creates at the same moment cannot both pass the check.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="protector">Encrypts the mailbox password</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert</param>
public sealed class CreateSourceAccountCommandHandler(
    ISourceAccountRepository repository,
    ISecretProtector protector,
    IAuditusClock clock,
    IMailboxCreationLock creationLock) : IRequestHandler<CreateSourceAccountCommand, CreateSourceAccountOutcome>
{
    private const string InboxFolder = "INBOX";

    public async Task<CreateSourceAccountOutcome> Handle(CreateSourceAccountCommand request, CancellationToken cancellationToken)
    {
        var displayName = AccountDisplayNameRule.Normalize(request.Input.DisplayName);
        if (displayName.Length == 0)
        {
            return new CreateSourceAccountOutcome(CreateSourceAccountResult.InvalidName, null);
        }

        using (await creationLock.AcquireAsync(cancellationToken))
        {
            var existing = await repository.ListAsync(cancellationToken);
            if (existing.Any(stored => SourceAccountMailbox.IsMailbox(stored, request.Input.Host, request.Input.UserName)))
            {
                return new CreateSourceAccountOutcome(CreateSourceAccountResult.AlreadyExists, null);
            }

            var account = new SourceAccount
            {
                Id = Guid.NewGuid(),
                Kind = SourceKind.Imap,
                AuthKind = SourceAuthKind.Password,
                DisplayName = displayName,
                Host = request.Input.Host,
                Port = request.Input.Port,
                UseSsl = request.Input.UseSsl,
                UserName = request.Input.UserName,
                ProtectedSecret = protector.Protect(request.Input.Password),
                Folder = InboxFolder,
                IsEnabled = true,
                IconKey = request.Input.IconKey,
                CreatedUtc = clock.UtcNow,
            };

            await repository.AddAsync(account, cancellationToken);
            return new CreateSourceAccountOutcome(CreateSourceAccountResult.Created, account.Id);
        }
    }
}
