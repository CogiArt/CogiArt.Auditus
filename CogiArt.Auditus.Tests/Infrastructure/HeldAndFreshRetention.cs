// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>A retention whose held value differs from the one a fresh question brings.</summary>
/// <param name="held">The days held; null stands for a value that is not known</param>
/// <param name="fresh">The days a fresh question answers; null stands for a value that is not known</param>
internal sealed class HeldAndFreshRetention(int? held, int? fresh) : IConversationRetention
{
    public int? Days => held;

    public DateTime? ExpiredAtOrBefore(DateTime nowUtc) => Cutoff(nowUtc, held);

    public Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Cutoff(nowUtc, fresh));

    private static DateTime? Cutoff(DateTime nowUtc, int? days) => days is { } value ? nowUtc.AddDays(-value) : null;
}
