// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// A channel plugin runner for tests: answers the set results and records every call (input, state, window start, id, conversation).
/// Without a set result a run ends <see cref="PluginRunOutcome.Unavailable"/>. The API test host registers it only while the
/// application registers no runner of its own.
/// </summary>
public sealed class FakeChannelPluginRunner : IChannelPluginRunner
{
    public PluginCheckResult Check { get; set; } = new(PluginRunOutcome.Unavailable, null);

    public PluginReadResult Read { get; set; } = PluginReadResult.Ended(PluginRunOutcome.Unavailable);

    public PluginReadOneResult ReadOne { get; set; } = new(PluginRunOutcome.Unavailable, null);

    public Exception? Throws { get; set; }

    public List<PluginRunInput> Checks { get; } = [];

    public List<(PluginRunInput Input, string? State, DateTime SinceUtc, int MaxMessages)> Reads { get; } = [];

    public List<(string Id, string? Conversation)> ReadOnes { get; } = [];

    public Task<PluginCheckResult> CheckAsync(PluginRunInput input, CancellationToken cancellationToken)
    {
        Checks.Add(input);
        return Throws is null ? Task.FromResult(Check) : Task.FromException<PluginCheckResult>(Throws);
    }

    public Task<PluginReadResult> ReadAsync(
        PluginRunInput input, string? state, DateTime sinceUtc, int maxMessages, CancellationToken cancellationToken)
    {
        Reads.Add((input, state, sinceUtc, maxMessages));
        return Throws is null ? Task.FromResult(Read) : Task.FromException<PluginReadResult>(Throws);
    }

    public Task<PluginReadOneResult> ReadOneAsync(PluginRunInput input, string id, string? conversation, CancellationToken cancellationToken)
    {
        ReadOnes.Add((id, conversation));
        return Throws is null ? Task.FromResult(ReadOne) : Task.FromException<PluginReadOneResult>(Throws);
    }
}
