// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists the installed channel plugins with their texts in one language.
/// </summary>
/// <param name="Language">A two-letter language; another value gives the manifest texts</param>
public sealed record GetChannelPluginsQuery(string? Language) : IRequest<IReadOnlyList<ChannelPluginSummary>>;
