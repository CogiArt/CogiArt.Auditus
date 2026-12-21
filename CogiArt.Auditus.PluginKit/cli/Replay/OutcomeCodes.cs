// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// The words a recording uses for a run that the host ended (<c>expect.error</c>).
/// </summary>
public static class OutcomeCodes
{
    public const string SignInRequired = "signInRequired";
    public const string RateLimited = "pluginRateLimited";
    public const string Unavailable = "pluginUnavailable";
    public const string Failed = "pluginFailed";
    public const string TimeLimit = "pluginTimeLimit";

    /// <summary>
    /// The word of an outcome that is not Ok.
    /// </summary>
    /// <param name="outcome">How the run ended</param>
    public static string Of(PluginRunOutcome outcome) => outcome switch
    {
        PluginRunOutcome.SignInRequired => SignInRequired,
        PluginRunOutcome.RateLimited => RateLimited,
        PluginRunOutcome.Unavailable => Unavailable,
        PluginRunOutcome.TimeLimit => TimeLimit,
        _ => Failed,
    };
}
