// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Assistant;

/// <summary>
/// The daily token budget of Auditus for the speech area of the CogiArt.Common library (AI correction and local cleanup): a call fits
/// only while the day's budget holds its estimate and its usage can be recorded (<see cref="AssistantUsageMeter"/>, the same budget as
/// the assistant and the mail processing), and the tokens of every call that was made are stored in <c>llm_usage_day</c>.
/// </summary>
/// <param name="usage">Reads and stores the day's usage</param>
/// <param name="settings">The effective daily budget</param>
/// <param name="breaker">The process-wide tally of usage that could not be stored</param>
/// <param name="clock">Names the installation's day</param>
/// <param name="logger">Receives the count of a refused write</param>
public sealed class AuditusLlmUsageMeter(
    ILlmUsageRepository usage,
    IAuditusSettingsProvider settings,
    UsageRecordingBreaker breaker,
    IAuditusClock clock,
    ILogger<AuditusLlmUsageMeter> logger) : ILlmUsageMeter
{
    private readonly AssistantUsageMeter _meter = new(usage, settings, breaker, clock, logger);

    public async Task<bool> MayCallAsync(int estimatedTokens, CancellationToken cancellationToken) =>
        await _meter.CheckAsync(estimatedTokens, cancellationToken) is null;

    public Task RecordAsync(int inputTokens, int outputTokens) => _meter.RecordAsync(inputTokens, outputTokens);
}
