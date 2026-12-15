// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The one shared named HTTP client of all channel plugins: its name, its fixed generic user agent and its answer limits. Its allow-list
/// is bound to each request from the plugin's manifest.
/// </summary>
public static class ChannelPluginHttpConstants
{
    public const string HttpClientName = "ChannelPlugin";
    public const string UserAgent = "Klacks.Distill";
    public const int TimeoutSeconds = 20;
    public const int MaxJsonDepth = 64;
    public const int MaxQueryValueChars = 1000;
    public const int MinEchoCheckChars = 8;

    public static readonly NetworkClientOptions ClientOptions =
        new(TimeoutSeconds, ChannelPluginLimits.MaxAnswerBytes, MaxJsonDepth, UserAgent, null);
}
