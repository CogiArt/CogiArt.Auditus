// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The facade of the channel plugins (<see cref="IChannelPluginRunner"/>): one sandbox run per call, the result checked by
/// <see cref="PluginOutputRules"/>; a <c>check</c> that returns null means the credential or user is not accepted (sign-in
/// required). It needs no web host: give it the factory of the named client, or a
/// <see cref="StandalonePluginHttpClientFactory"/> around a replay transport. It logs one line per run that did not end Ok or dropped
/// messages, with the plugin id, the outcome, counts and an exception type name only.
/// </summary>
/// <param name="clients">Creates the guarded plugin client</param>
/// <param name="time">The clock of the run's <c>nowUtc</c></param>
/// <param name="logger">The logger</param>
/// <param name="options">The run limits, or null for <see cref="ChannelPluginRunOptions.Default"/></param>
public sealed class ChannelPluginRunner(
    IHttpClientFactory clients, TimeProvider time, ILogger<ChannelPluginRunner> logger, ChannelPluginRunOptions? options = null)
    : IChannelPluginRunner
{
    private readonly PluginSandbox _sandbox = new(new PluginHttpGateway(clients), options ?? ChannelPluginRunOptions.Default);

    public async Task<PluginCheckResult> CheckAsync(PluginRunInput input, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var run = await _sandbox.RunAsync(
            input with { Account = null }, new PluginScriptRequest(PluginScriptFunction.Check, null, now, now, ChannelPluginLimits.MaxMessages),
            cancellationToken);
        if (run.Outcome != PluginRunOutcome.Ok)
        {
            Log(input, run.Outcome, 0, 0, run.ExceptionType);
            return new PluginCheckResult(run.Outcome, null, run.RetryAfterSeconds);
        }

        var result = run.Result!.Value;
        var identity = PluginOutputRules.IdentityOf(result);
        var outcome = identity is not null ? PluginRunOutcome.Ok
            : result.ValueKind == System.Text.Json.JsonValueKind.Null ? PluginRunOutcome.SignInRequired
            : PluginRunOutcome.Failed;
        Log(input, outcome, 0, 0, null);
        return new PluginCheckResult(outcome, identity);
    }

    public async Task<PluginReadResult> ReadAsync(
        PluginRunInput input, string? state, DateTime sinceUtc, int maxMessages, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(maxMessages, 1, ChannelPluginLimits.MaxMessages);
        var now = time.GetUtcNow().UtcDateTime;
        var run = await _sandbox.RunAsync(
            input, new PluginScriptRequest(PluginScriptFunction.Read, state, sinceUtc, now, limit), cancellationToken);
        if (run.Outcome != PluginRunOutcome.Ok)
        {
            Log(input, run.Outcome, 0, 0, run.ExceptionType);
            return PluginReadResult.Ended(run.Outcome, run.RetryAfterSeconds);
        }

        var result = PluginOutputRules.ReadOf(run.Result!.Value, sinceUtc, now, limit);
        Log(input, result.Outcome, result.Messages.Count, result.Dropped, null);
        return result;
    }

    public async Task<PluginReadOneResult> ReadOneAsync(
        PluginRunInput input, string id, string? conversation, CancellationToken cancellationToken)
    {
        if (!PluginManifestRules.IsSegmentValue(id) || (conversation is not null && !PluginManifestRules.IsSegmentValue(conversation)))
        {
            return new PluginReadOneResult(PluginRunOutcome.Failed, null);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var run = await _sandbox.RunAsync(
            input, new PluginScriptRequest(PluginScriptFunction.ReadOne, null, DateTime.MinValue, now, 1, id, conversation),
            cancellationToken);
        if (run.Outcome != PluginRunOutcome.Ok)
        {
            Log(input, run.Outcome, 0, 0, run.ExceptionType);
            return new PluginReadOneResult(run.Outcome, null, run.RetryAfterSeconds);
        }

        var message = run.Result!.Value.ValueKind == System.Text.Json.JsonValueKind.Null ? null : PluginOutputRules.MessageOf(run.Result.Value, now);
        Log(input, PluginRunOutcome.Ok, message is null ? 0 : 1, 0, null);
        return new PluginReadOneResult(PluginRunOutcome.Ok, message);
    }

    private void Log(PluginRunInput input, PluginRunOutcome outcome, int count, int dropped, string? exceptionType)
    {
        if (outcome == PluginRunOutcome.Ok && dropped == 0)
        {
            return;
        }

        if (exceptionType is not null)
        {
            logger.LogWarning(
                "Plugin run {PluginId} ended: {Outcome} ({ExceptionType})", input.Package.Manifest.Id, outcome, exceptionType);
        }
        else
        {
            logger.LogWarning(
                "Plugin run {PluginId} ended: {Outcome}, {Count} messages, {Dropped} dropped", input.Package.Manifest.Id, outcome, count, dropped);
        }
    }
}
