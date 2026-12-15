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
/// Reads a package and describes it for the install dialog; stores nothing and runs nothing. A refused package answers the word of
/// its reason; an update that would drop or retype a field an account uses answers <c>fieldInUse</c> (<see cref="PluginFieldUse"/>).
/// For an update the answer names the installed version and what the update adds to its access.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="accounts">The stored settings of the plugin's accounts</param>
/// <param name="reader">Reads and checks the package</param>
public sealed class PreviewChannelPluginCommandHandler(
    IChannelPluginRepository plugins, ISourceAccountRepository accounts, PluginPackageReader reader)
    : IRequestHandler<PreviewChannelPluginCommand, ChannelPluginPreviewOutcome>
{
    public async Task<ChannelPluginPreviewOutcome> Handle(PreviewChannelPluginCommand request, CancellationToken cancellationToken)
    {
        var read = reader.Read(request.Package);
        if (!read.IsOk)
        {
            return new ChannelPluginPreviewOutcome(null, PluginPackageRefusalWords.Of(read.Refusal!.Value));
        }

        var installed = await plugins.FindAsync(read.Package.Manifest.Id, cancellationToken);
        var installedPackage = installed is null ? null : reader.Read(installed.Package).Package;
        if (installed is not null
            && PluginFieldUse.AnyInUse(
                installedPackage?.Manifest, read.Package.Manifest, await accounts.ListPluginSettingsAsync(installed.Id, cancellationToken)))
        {
            return new ChannelPluginPreviewOutcome(null, PluginPackageRefusalWords.Of(PluginPackageRefusal.FieldInUse));
        }

        return new ChannelPluginPreviewOutcome(
            ChannelPluginDescriptions.Preview(
                read.Package, installed, installedPackage, ChannelPluginDescriptions.LanguageOf(request.Language)),
            null);
    }
}
