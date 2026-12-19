// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Mcp.Tokens;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The call count the library's token list shows (<see cref="IMcpTokenCallCounter"/>): the rows of Distill's call log per token in the
/// last <see cref="McpDefaults.CallCountWindowDays"/> days. Only the tokens of the list are answered.
/// </summary>
/// <param name="callLog">Counts the calls per token</param>
/// <param name="time">Names now</param>
public sealed class DistillMcpCallCounter(IMcpCallLogRepository callLog, TimeProvider time) : IMcpTokenCallCounter
{
    public int WindowDays => McpDefaults.CallCountWindowDays;

    public async Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> tokenIds, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().UtcDateTime.AddDays(-WindowDays);
        var counts = await callLog.CountPerTokenSinceAsync(since, cancellationToken);
        return tokenIds.Distinct().ToDictionary(id => id, id => counts.GetValueOrDefault(id));
    }
}
