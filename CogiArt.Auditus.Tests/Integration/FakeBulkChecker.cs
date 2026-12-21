// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Integration;

internal sealed class FakeBulkChecker : IBulkRelevanceChecker
{
    internal const int TokensPerCall = 10;

    internal List<long> CheckedUids { get; } = [];

    internal HashSet<long> RelevantUids { get; } = [];

    internal HashSet<long> UidsWithoutAnswer { get; } = [];

    internal HashSet<long> UidsWithUnavailableProvider { get; } = [];

    internal HashSet<long> UidsThatThrow { get; } = [];

    internal string FailureMessage { get; set; } = "checker failed";

    internal HashSet<long> UidsRefusedAsExcluded { get; } = [];

    public Task<BulkCheckOutcome> CheckAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, CancellationToken cancellationToken)
    {
        CheckedUids.Add(message.Uid);
        if (UidsRefusedAsExcluded.Contains(message.Uid))
        {
            throw new AiExcludedMessageException(messageRef.Id);
        }

        if (UidsThatThrow.Contains(message.Uid))
        {
            throw new InvalidOperationException(FailureMessage);
        }

        if (UidsWithUnavailableProvider.Contains(message.Uid))
        {
            return Task.FromResult(new BulkCheckOutcome(null, TokensPerCall, 0, ProviderUnavailable: true));
        }

        bool? verdict = UidsWithoutAnswer.Contains(message.Uid) ? null : RelevantUids.Contains(message.Uid);
        return Task.FromResult(new BulkCheckOutcome(verdict, TokensPerCall, 0));
    }
}
