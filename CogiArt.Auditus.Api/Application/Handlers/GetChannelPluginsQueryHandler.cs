// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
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
/// Lists the installed channel plugins, ordered by name, with their account counts; each stored package is read again for its texts,
/// fields and access (a package that no longer reads is listed with its stored id, version and name only).
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="reader">Reads a stored package</param>
public sealed class GetChannelPluginsQueryHandler(IChannelPluginRepository plugins, PluginPackageReader reader)
    : IRequestHandler<GetChannelPluginsQuery, IReadOnlyList<ChannelPluginSummary>>
{
    public async Task<IReadOnlyList<ChannelPluginSummary>> Handle(GetChannelPluginsQuery request, CancellationToken cancellationToken)
    {
        var language = ChannelPluginDescriptions.LanguageOf(request.Language);
        var listed = await plugins.ListAsync(cancellationToken);
        return listed
            .Select(entry => ChannelPluginDescriptions.Summary(entry.Plugin, reader.Read(entry.Plugin.Package).Package, entry.Accounts, language))
            .ToList();
    }
}
