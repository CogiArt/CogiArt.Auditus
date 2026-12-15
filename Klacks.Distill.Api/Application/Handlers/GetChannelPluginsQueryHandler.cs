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
