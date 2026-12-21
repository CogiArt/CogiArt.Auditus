// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The facade of the channel plugins (<see cref="IChannelPluginRunner"/>): one sandbox run per call, the result checked by
/// <see cref="PluginOutputRules"/>; a <c>check</c> that returns null means the credential or user is not accepted (sign-in
/// required). It needs no web host: give it the factory of the named client, or a
/// <see cref="StandalonePluginHttpClientFactory"/> around a replay transport. Only a real null from <c>readOne</c> means the message is
/// gone; any other value that is no valid message with the requested id (and the requested conversation, when one was given) fails
/// the run. It logs one line per run that did not end Ok or dropped messages, with the plugin id, the outcome, counts and a reason
/// code (an exception type name or a refusal code) only.
/// </summary>
/// <param name="clients">Creates the guarded plugin client</param>
/// <param name="time">The clock of the run's <c>nowUtc</c></param>
/// <param name="logger">The logger</param>
/// <param name="options">The run limits, or null for <see cref="ChannelPluginRunOptions.Default"/></param>
public sealed class ChannelPluginRunner(
    IHttpClientFactory clients, TimeProvider time, ILogger<ChannelPluginRunner> logger, ChannelPluginRunOptions? options = null)
    : IChannelPluginRunner
{
    private const string MessageRejectedReason = "MessageRejected";

    private readonly PluginSandbox _sandbox = new(new PluginHttpGateway(clients), options ?? ChannelPluginRunOptions.Default);

    public async Task<PluginCheckResult> CheckAsync(PluginRunInput input, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var run = await _sandbox.RunAsync(
            input with { Account = null }, new PluginScriptRequest(PluginScriptFunction.Check, null, now, now, ChannelPluginLimits.MaxMessages),
            cancellationToken);
        if (run.Outcome != PluginRunOutcome.Ok)
        {
            Log(input, run.Outcome, 0, 0, run.Reason);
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
            Log(input, run.Outcome, 0, 0, run.Reason);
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
            Log(input, run.Outcome, 0, 0, run.Reason);
            return new PluginReadOneResult(run.Outcome, null, run.RetryAfterSeconds);
        }

        if (run.Result!.Value.ValueKind == System.Text.Json.JsonValueKind.Null)
        {
            return new PluginReadOneResult(PluginRunOutcome.Ok, null);
        }

        var message = PluginOutputRules.MessageOf(run.Result.Value, now);
        if (message is null || message.Id != id || (conversation is not null && message.Conversation != conversation))
        {
            Log(input, PluginRunOutcome.Failed, 0, 0, MessageRejectedReason);
            return new PluginReadOneResult(PluginRunOutcome.Failed, null);
        }

        return new PluginReadOneResult(PluginRunOutcome.Ok, message);
    }

    private void Log(PluginRunInput input, PluginRunOutcome outcome, int count, int dropped, string? reason)
    {
        if (outcome == PluginRunOutcome.Ok && dropped == 0)
        {
            return;
        }

        if (reason is not null)
        {
            logger.LogWarning("Plugin run {PluginId} ended: {Outcome} ({Reason})", input.Package.Manifest.Id, outcome, reason);
        }
        else
        {
            logger.LogWarning(
                "Plugin run {PluginId} ended: {Outcome}, {Count} messages, {Dropped} dropped", input.Package.Manifest.Id, outcome, count, dropped);
        }
    }
}
