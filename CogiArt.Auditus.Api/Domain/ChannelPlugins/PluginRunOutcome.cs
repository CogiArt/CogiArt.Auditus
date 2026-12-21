// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// How a plugin run ended. Everything but <see cref="Ok"/> was ended by the host and is not catchable by the script.
/// </summary>
public enum PluginRunOutcome
{
    Ok = 0,
    SignInRequired = 1,
    RateLimited = 2,
    Unavailable = 3,
    TimeLimit = 4,
    Failed = 5,
}
