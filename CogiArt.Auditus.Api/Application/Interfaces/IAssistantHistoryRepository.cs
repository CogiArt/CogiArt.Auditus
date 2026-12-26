// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The assistant's running thread. Every call commits at once. The thread expires as a whole, a fixed number of days after its newest
/// message; a read returns nothing of an expired thread, also before the daily sweep has deleted it.
/// </summary>
public interface IAssistantHistoryRepository
{
    /// <summary>
    /// Stores the messages together or not at all; an expired thread is deleted first.
    /// </summary>
    Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken);

    /// <summary>
    /// The newest <paramref name="take"/> messages of the thread unless it expired, oldest first.
    /// </summary>
    /// <param name="take">The most messages to return</param>
    Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the thread when its retention time is over; returns how many messages.
    /// </summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every message; returns how many.
    /// </summary>
    Task<int> DeleteAllAsync(CancellationToken cancellationToken);
}
