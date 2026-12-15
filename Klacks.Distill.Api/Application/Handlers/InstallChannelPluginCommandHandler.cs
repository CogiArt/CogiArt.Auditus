// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Installs or updates a channel plugin from exactly the bytes the preview described: their SHA-256 must be the one the request names
/// (else <c>hashMismatch</c>, before the package is read), the package must read, and an update must not drop or retype a field an
/// account uses (<c>fieldInUse</c>). The installed package must still be the one the preview compared with (its hash, or none):
/// a plugin installed, changed or removed in between is a conflict. A new plugin is stored switched on; an update replaces the stored package only while it is still
/// the one read here (a change in between is a conflict) and keeps its switch. Every stored change writes a row of the sign-in log,
/// which alerts the owner (foreign code reads messages). Log lines carry the plugin id and the result only.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="accounts">The stored settings of the plugin's accounts</param>
/// <param name="reader">Reads and checks the package</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="clock">Install time</param>
/// <param name="logger">Logs the result</param>
public sealed class InstallChannelPluginCommandHandler(
    IChannelPluginRepository plugins,
    ISourceAccountRepository accounts,
    PluginPackageReader reader,
    SignInEventRecorder events,
    IDistillClock clock,
    ILogger<InstallChannelPluginCommandHandler> logger)
    : IRequestHandler<InstallChannelPluginCommand, ChannelPluginInstallOutcome>
{
    public async Task<ChannelPluginInstallOutcome> Handle(InstallChannelPluginCommand request, CancellationToken cancellationToken)
    {
        if (!string.Equals(PluginPackageReader.HashOf(request.Package), request.Sha256, StringComparison.Ordinal))
        {
            return Refused(PluginPackageRefusal.HashMismatch);
        }

        var read = reader.Read(request.Package);
        if (!read.IsOk)
        {
            return Refused(read.Refusal!.Value);
        }

        var row = ChannelPluginDescriptions.RowOf(read.Package, request.Package, clock.UtcNow);
        var installed = await plugins.FindAsync(row.Id, cancellationToken);
        if (!string.Equals(installed?.Sha256, request.InstalledSha256, StringComparison.Ordinal))
        {
            return new ChannelPluginInstallOutcome(ChannelPluginInstallResult.Conflict, null, null);
        }

        var installedManifest = installed is null ? null : reader.Read(installed.Package).Package?.Manifest;
        var saved = installed is null
            ? await plugins.SaveAsync(row, null, cancellationToken)
            : await plugins.UpdateAsync(
                row, installed.Sha256, settings => PluginFieldUse.AnyInUse(installedManifest, read.Package.Manifest, settings), cancellationToken);
        logger.LogInformation("Channel plugin {PluginId} install ended with {Result}", row.Id, saved);
        if (saved == ChannelPluginSaveResult.FieldInUse)
        {
            return Refused(PluginPackageRefusal.FieldInUse);
        }

        if (saved == ChannelPluginSaveResult.Conflict)
        {
            return new ChannelPluginInstallOutcome(ChannelPluginInstallResult.Conflict, null, null);
        }

        await events.RecordAsync(
            SignInEventKind.ChannelPluginsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new ChannelPluginInstallOutcome(
            saved == ChannelPluginSaveResult.Installed ? ChannelPluginInstallResult.Installed : ChannelPluginInstallResult.Updated,
            new ChannelPluginInstalled(row.Id, row.Version),
            null);
    }

    private static ChannelPluginInstallOutcome Refused(PluginPackageRefusal refusal) =>
        new(ChannelPluginInstallResult.Refused, null, PluginPackageRefusalWords.Of(refusal));
}
