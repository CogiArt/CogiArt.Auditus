// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// How the end of a plugin's <c>check</c> maps to the answers of the account routes and the connection test: sign-in required is a
/// refused credential, a rate limit stays a rate limit, everything else (unavailable, time limit, failed, an Ok without a usable user
/// id) means the server could not be used.
/// </summary>
public static class PluginAccountChecks
{
    /// <param name="userId">The user id the check answered</param>
    public static bool IsUserId(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && userId.Length <= ChannelPluginColumnLimits.UserIdLength;

    /// <param name="outcome">How the check ended</param>
    public static CreatePluginAccountResult CreateResultOf(PluginRunOutcome outcome) => outcome switch
    {
        PluginRunOutcome.SignInRequired => CreatePluginAccountResult.CredentialRefused,
        PluginRunOutcome.RateLimited => CreatePluginAccountResult.RateLimited,
        _ => CreatePluginAccountResult.Unavailable,
    };

    /// <param name="outcome">How the check ended</param>
    public static ReplacePluginSecretResult ReplaceResultOf(PluginRunOutcome outcome) => outcome switch
    {
        PluginRunOutcome.SignInRequired => ReplacePluginSecretResult.CredentialRefused,
        PluginRunOutcome.RateLimited => ReplacePluginSecretResult.RateLimited,
        _ => ReplacePluginSecretResult.Unavailable,
    };

    /// <param name="outcome">How the check ended</param>
    public static SourceConnectionTestKind TestKindOf(PluginRunOutcome outcome) => outcome switch
    {
        PluginRunOutcome.SignInRequired => SourceConnectionTestKind.SignInRequired,
        PluginRunOutcome.RateLimited => SourceConnectionTestKind.PluginRateLimited,
        PluginRunOutcome.Unavailable => SourceConnectionTestKind.PluginUnavailable,
        PluginRunOutcome.TimeLimit => SourceConnectionTestKind.PluginTimeLimit,
        _ => SourceConnectionTestKind.PluginFailed,
    };
}
