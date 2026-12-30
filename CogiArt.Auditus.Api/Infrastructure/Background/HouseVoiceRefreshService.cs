// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Infrastructure.Background;

/// <summary>
/// Asks for the voice of the shared settings at the start and then every few minutes, sooner while the other app has not been reached
/// yet. A failure is logged with its type only and the next round asks again.
/// </summary>
/// <param name="scopes">A scope for each round</param>
/// <param name="timeProvider">Times the rounds</param>
/// <param name="logger">Receives failure types</param>
public sealed class HouseVoiceRefreshService(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<HouseVoiceRefreshService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var retry = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                retry = await scope.ServiceProvider.GetRequiredService<IHouseVoice>().RefreshAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("The voice of the shared settings could not be read ({ExceptionType})", exception.GetType().Name);
            }

            await Task.Delay(retry ? RetryInterval : Interval, timeProvider, stoppingToken);
        }
    }
}
