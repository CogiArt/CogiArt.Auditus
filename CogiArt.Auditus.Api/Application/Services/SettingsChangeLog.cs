// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Writes into the action log what saving on a settings page changed, one entry per changed value with the old and the new one; a value
/// saved as it was writes nothing. The caller opens the transaction that holds the save and its entry.
/// </summary>
/// <param name="log">The action log</param>
/// <param name="time">Names the time of the entry</param>
public sealed class SettingsChangeLog(IAssistantActionLogRepository log, TimeProvider time)
{
    public async Task RecordAsync(AssistantActionKind kind, string before, string after, CancellationToken cancellationToken)
    {
        if (string.Equals(before, after, StringComparison.Ordinal))
        {
            return;
        }

        await log.AddAsync(
            new AssistantActionLogEntry
            {
                Id = Guid.NewGuid(),
                CreatedUtc = time.GetUtcNow().UtcDateTime,
                Kind = kind,
                Origin = AssistantActionOrigin.SettingsPage,
                Outcome = AssistantActionOutcome.Executed,
                BeforeValue = before,
                AfterValue = after,
            },
            cancellationToken);
    }
}
