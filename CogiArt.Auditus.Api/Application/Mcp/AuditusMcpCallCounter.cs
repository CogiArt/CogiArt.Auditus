// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// The call count the library's token list shows (<see cref="IMcpTokenCallCounter"/>): the rows of Auditus' call log per token in the
/// last <see cref="McpDefaults.CallCountWindowDays"/> days. Only the tokens of the list are answered.
/// </summary>
/// <param name="callLog">Counts the calls per token</param>
/// <param name="time">Names now</param>
public sealed class AuditusMcpCallCounter(IMcpCallLogRepository callLog, TimeProvider time) : IMcpTokenCallCounter
{
    public int WindowDays => McpDefaults.CallCountWindowDays;

    public async Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> tokenIds, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().UtcDateTime.AddDays(-WindowDays);
        var counts = await callLog.CountPerTokenSinceAsync(since, cancellationToken);
        return tokenIds.Distinct().ToDictionary(id => id, id => counts.GetValueOrDefault(id));
    }
}
