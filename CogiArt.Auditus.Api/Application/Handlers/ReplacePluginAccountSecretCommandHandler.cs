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
/// Replaces the secret fields of a channel plugin account. An unknown account, one of another kind and one whose plugin is missing,
/// switched off or unreadable are refused before anything runs. Only the secret fields may be given; with the stored settings the
/// plugin's <c>check</c> runs once and must answer the same user (the keyed hash of plugin id, stored host and user id equals the
/// stored external id), otherwise nothing changes (a wrong credential never overwrites a working one). The store is conditional on the
/// secret read here; it clears the "needs a new sign-in" flag and the last error and keeps cursors, references and notes.
/// </summary>
/// <param name="repository">Reads the account and stores the new secret</param>
/// <param name="runtime">Loads the installed package</param>
/// <param name="runner">Runs the plugin's check</param>
/// <param name="protector">Encrypts the secret values</param>
/// <param name="logger">Logs the result kind and the account id</param>
public sealed class ReplacePluginAccountSecretCommandHandler(
    ISourceAccountRepository repository,
    PluginAccountRuntime runtime,
    IChannelPluginRunner runner,
    ISecretProtector protector,
    ILogger<ReplacePluginAccountSecretCommandHandler> logger)
    : IRequestHandler<ReplacePluginAccountSecretCommand, ReplacePluginSecretOutcome>
{
    public async Task<ReplacePluginSecretOutcome> Handle(ReplacePluginAccountSecretCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return Outcome(ReplacePluginSecretResult.UnknownAccount);
        }

        if (!SourceAccountKinds.IsPlugin(account))
        {
            return Outcome(ReplacePluginSecretResult.NotPluginAccount);
        }

        var load = await runtime.LoadAsync(account.PluginId, cancellationToken);
        var settings = PluginFieldValues.Read(account.PluginSettings);
        if (load.Package is not { } package || settings is null)
        {
            return Outcome(ReplacePluginSecretResult.PluginMissing);
        }

        var values = PluginAccountValuesRule.Check(package.Manifest.Fields, request.Input.Values, secretsOnly: true);
        if (values.Invalid)
        {
            return new ReplacePluginSecretOutcome(ReplacePluginSecretResult.Invalid, values.Field, null);
        }

        if (PluginSecretRules.TooShortField(package.Manifest, values.Secrets) is { } tooShort)
        {
            return new ReplacePluginSecretOutcome(ReplacePluginSecretResult.Invalid, tooShort, null);
        }

        var check = await runner.CheckAsync(
            new PluginRunInput(package, settings, new PluginSecretValues(values.Secrets), null), cancellationToken);
        if (check.Outcome != PluginRunOutcome.Ok || check.Account is not { } identity || !PluginAccountChecks.IsUserId(identity.UserId))
        {
            logger.LogWarning("Secret of plugin source account {AccountId} was not replaced: {Outcome}", account.Id, check.Outcome);
            return new ReplacePluginSecretOutcome(PluginAccountChecks.ReplaceResultOf(check.Outcome), null, check.RetryAfterSeconds);
        }

        if (!string.Equals(
                PluginAccountKey.Of(package.Manifest.Id, account.Host, identity.UserId), account.ExternalUserId, StringComparison.Ordinal))
        {
            logger.LogWarning("Secret of plugin source account {AccountId} was not replaced: another user", account.Id);
            return Outcome(ReplacePluginSecretResult.WrongUser);
        }

        var saved = await repository.SaveRenewedPluginSecretAsync(
            account.Id, account.ProtectedSecret, protector.Protect(PluginFieldValues.Write(values.Secrets)), cancellationToken);
        if (!saved)
        {
            return Outcome(ReplacePluginSecretResult.UnknownAccount);
        }

        logger.LogInformation("Secret of plugin source account {AccountId} was replaced", account.Id);
        return Outcome(ReplacePluginSecretResult.Replaced);
    }

    private static ReplacePluginSecretOutcome Outcome(ReplacePluginSecretResult result) => new(result, null, null);
}
