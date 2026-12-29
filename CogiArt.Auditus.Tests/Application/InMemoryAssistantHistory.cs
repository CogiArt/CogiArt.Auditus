// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The assistant history in memory: it returns the newest messages oldest first like the repository and keeps what was added.
/// </summary>
internal sealed class InMemoryAssistantHistory : IAssistantHistoryRepository
{
    internal List<AssistantMessage> Stored { get; } = [];

    internal int AddCalls { get; private set; }

    public Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken)
    {
        AddCalls++;
        Stored.AddRange(messages);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AssistantMessage>>(Stored.TakeLast(Math.Max(take, 0)).ToList());

    public Task<int?> DeleteExpiredAsync(CancellationToken cancellationToken) => Task.FromResult<int?>(0);

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken)
    {
        var count = Stored.Count;
        Stored.Clear();
        return Task.FromResult(count);
    }
}
