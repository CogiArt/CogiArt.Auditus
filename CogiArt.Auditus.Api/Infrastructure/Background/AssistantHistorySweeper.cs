// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Infrastructure.Background;

/// <summary>
/// Deletes the assistant messages and the entries of the action audit whose retention time is over (each on its own, so one failing
/// does not stop the other): once when the service starts and then every
/// <see cref="AssistantDefaults.HistorySweepIntervalHours"/> hours, on the injected clock; while the retention time of the messages
/// is not known, again after <see cref="AssistantDefaults.HistorySweepRetryMinutes"/> minute. A failed sweep is logged by exception type
/// only and the next one runs as planned; no exception leaves the loop (it would stop the host), and the service ends quietly when
/// the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per sweep for the scoped repository</param>
/// <param name="timeProvider">Drives the pauses</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class AssistantHistorySweeper(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<AssistantHistorySweeper> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(AssistantDefaults.HistorySweepIntervalHours);
    private static readonly TimeSpan RetentionUnknownRetry = TimeSpan.FromMinutes(AssistantDefaults.HistorySweepRetryMinutes);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                var pause = await SweepAsync(stoppingToken) ? Interval : RetentionUnknownRetry;
                await Task.Delay(pause, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // False when the history was not looked at because its retention time is not known.
    private async Task<bool> SweepAsync(CancellationToken stoppingToken)
    {
        var retentionKnown = true;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            retentionKnown = await scope.ServiceProvider.GetRequiredService<IAssistantHistoryRepository>()
                .DeleteExpiredAsync(stoppingToken) is not null;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the assistant history failed ({ExceptionType})", exception.GetType().Name);
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAssistantActionLogRepository>().DeleteExpiredAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the assistant action audit failed ({ExceptionType})", exception.GetType().Name);
        }

        return retentionKnown;
    }
}
