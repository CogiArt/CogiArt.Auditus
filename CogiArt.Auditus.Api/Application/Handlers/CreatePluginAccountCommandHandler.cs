// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores a new channel plugin account. The plugin must be installed, switched on and readable; the values must fit its fields
/// (<see cref="PluginAccountValuesRule"/>) and a given name must not be empty after cleaning; then the plugin's <c>check</c> runs
/// once, outside every lock, with the settings and the secrets. A refused credential, a rate limit, an unusable server or a failed
/// run store nothing, and neither does an answer without a user id of 1 to <see cref="ChannelPluginColumnLimits.UserIdLength"/>
/// characters. The account keeps the plain user id and name for later runs and, as its external id, the keyed hash of plugin id,
/// host and user id (<see cref="PluginAccountKey"/>), which the unique index uses to refuse a second account of the same user; the
/// secret values are stored encrypted as JSON (an empty object when the plugin has none). It is always stored notify-only (D6).
/// Under the application-wide creation lock the account is inserted unless it exists. Log lines carry the account id, the plugin id
/// and a kind only.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="runtime">Loads the installed package</param>
/// <param name="runner">Runs the plugin's check</param>
/// <param name="protector">Encrypts the secret values</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the insert with every other account creation</param>
/// <param name="logger">Logs the result kind</param>
public sealed class CreatePluginAccountCommandHandler(
    ISourceAccountRepository repository,
    PluginAccountRuntime runtime,
    IChannelPluginRunner runner,
    ISecretProtector protector,
    IAuditusClock clock,
    IMailboxCreationLock creationLock,
    ILogger<CreatePluginAccountCommandHandler> logger) : IRequestHandler<CreatePluginAccountCommand, CreatePluginAccountOutcome>
{
    public async Task<CreatePluginAccountOutcome> Handle(CreatePluginAccountCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var load = await runtime.LoadAsync(input.PluginId, cancellationToken);
        if (load.Package is not { } package)
        {
            return Outcome(CreatePluginAccountResult.PluginMissing);
        }

        if (!string.IsNullOrWhiteSpace(input.DisplayName) && AccountDisplayNameRule.Normalize(input.DisplayName).Length == 0)
        {
            return Outcome(CreatePluginAccountResult.Invalid);
        }

        var values = PluginAccountValuesRule.Check(package.Manifest.Fields, input.Values, secretsOnly: false);
        if (values.Invalid)
        {
            return new CreatePluginAccountOutcome(CreatePluginAccountResult.Invalid, null, values.Field, null);
        }

        if (PluginSecretRules.TooShortField(package.Manifest, values.Secrets) is { } tooShort)
        {
            return new CreatePluginAccountOutcome(CreatePluginAccountResult.Invalid, null, tooShort, null);
        }

        var check = await runner.CheckAsync(
            new PluginRunInput(package, values.Settings, new PluginSecretValues(values.Secrets), null), cancellationToken);
        if (check.Outcome != PluginRunOutcome.Ok || check.Account is not { } identity || !PluginAccountChecks.IsUserId(identity.UserId))
        {
            logger.LogWarning("Plugin account of {PluginId} was not created: {Outcome}", input.PluginId, check.Outcome);
            return new CreatePluginAccountOutcome(PluginAccountChecks.CreateResultOf(check.Outcome), null, null, check.RetryAfterSeconds);
        }

        var userName = TextSanitizer.Clean(identity.UserName, FieldLimits.NameLength, allowLineBreaks: false);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Plugin,
            AuthKind = SourceAuthKind.PluginCredential,
            DisplayName = new[] { input.DisplayName, userName, package.Manifest.Name }
                .Select(AccountDisplayNameRule.Normalize).FirstOrDefault(name => name.Length > 0) ?? package.Manifest.Id,
            Host = values.Host,
            Port = values.Host.Length > 0 ? NetworkDefaults.HttpsPort : 0,
            UseSsl = values.Host.Length > 0,
            UserName = userName,
            ProtectedSecret = protector.Protect(PluginFieldValues.Write(values.Secrets)),
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = input.NotifyPreviewEnabled,
            IncludeBotMessages = input.IncludeBotMessages,
            IconKey = input.IconKey,
            ExternalUserId = PluginAccountKey.Of(package.Manifest.Id, values.Host, identity.UserId),
            PluginId = package.Manifest.Id,
            PluginSettings = PluginFieldValues.Write(values.Settings),
            PluginUserId = identity.UserId,
            CreatedUtc = clock.UtcNow,
        };

        PluginAccountAddResult added;
        using (await creationLock.AcquireAsync(cancellationToken))
        {
            added = await repository.AddPluginAsync(account, package.Sha256, cancellationToken);
        }

        if (added != PluginAccountAddResult.Added)
        {
            logger.LogWarning("Plugin account of {PluginId} was not created: {Result}", input.PluginId, added);
            return Outcome(added == PluginAccountAddResult.Exists ? CreatePluginAccountResult.AlreadyExists : CreatePluginAccountResult.PluginMissing);
        }

        logger.LogInformation("Plugin account {AccountId} of {PluginId} was created", account.Id, account.PluginId);
        return new CreatePluginAccountOutcome(
            CreatePluginAccountResult.Created, new PluginAccountCreated(account.Id, account.DisplayName), null, null);
    }

    private static CreatePluginAccountOutcome Outcome(CreatePluginAccountResult result) => new(result, null, null, null);
}
