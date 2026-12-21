// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// The fixed codes the MCP bridge adds to the codes the skills already answer with (InvalidParameter, InvalidId, PseudonymRefused,
/// SkillFailed and the like): a call that ran too long and a call that waited too long for the previous call of its token. A code never carries a received value.
/// </summary>
public static class McpErrorCodes
{
    public const string TimedOut = "TimedOut";
    public const string Busy = "Busy";
}
