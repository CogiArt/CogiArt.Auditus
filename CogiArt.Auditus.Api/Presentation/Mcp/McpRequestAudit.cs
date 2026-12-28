// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CogiArt.Auditus.Api.Presentation.Mcp;

/// <summary>
/// The request filters around the library's two tool handlers that write exactly one row of Auditus' call log per tools/list and
/// tools/call, however the call ends (<see cref="McpCallRecorder"/>), from the token of the request and the protocol era of its version.
/// A call that one of Auditus' tools ran carries the outcome and the tool name the tool reported (<see cref="McpCurrentCall"/>); a
/// result the library cut at the length limit is logged as Truncated; a name the library does not know (its protocol error InvalidParams)
/// is logged as UnknownTool with the word unknown, never the sent name; any other ending is Failed. A request without a token passes
/// through untouched (the route lets none reach the handlers).
/// </summary>
public static class McpRequestAudit
{
    public static McpRequestHandler<ListToolsRequestParams, ListToolsResult> ListTools(
        McpRequestHandler<ListToolsRequestParams, ListToolsResult> next) => async (request, cancellationToken) =>
    {
        if (Begin(request) is not { } call)
        {
            return await next(request, cancellationToken);
        }

        return await call.Recorder.RecordAsync(call.Context, McpCallMethod.ToolsList, async report =>
        {
            var result = await next(request, cancellationToken);
            report.Outcome = McpCallOutcome.Ok;
            return result;
        });
    };

    public static McpRequestHandler<CallToolRequestParams, CallToolResult> CallTool(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) => async (request, cancellationToken) =>
    {
        if (Begin(request) is not { } call)
        {
            return await next(request, cancellationToken);
        }

        return await call.Recorder.RecordAsync(call.Context, McpCallMethod.ToolsCall, async report =>
        {
            call.Current.Begin(call.Context.Era, report);
            CallToolResult result;
            try
            {
                result = await next(request, cancellationToken);
            }
            catch (McpProtocolException exception) when (exception.ErrorCode == McpErrorCode.InvalidParams)
            {
                report.Outcome = McpCallOutcome.UnknownTool;
                report.Tool = McpDefaults.UnknownToolName;
                throw;
            }

            if (result.IsError != true && call.Current.ReadableNames is { } names)
            {
                result.Meta ??= [];
                result.Meta[McpDefaults.ReadableNamesMetaKey] = names;
            }

            var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? string.Empty;
            report.ResultChars = text.Length;
            if (!report.ReportedByTool)
            {
                report.Outcome = result.IsError == true ? McpCallOutcome.ToolFailed : McpCallOutcome.Ok;
            }
            else if (result.IsError != true && text.EndsWith(McpToolTexts.Truncated, StringComparison.Ordinal))
            {
                report.Outcome = McpCallOutcome.Truncated;
            }

            return result;
        });
    };

    private static RecordedCall? Begin<TParams>(RequestContext<TParams> request)
    {
        if (McpCallerReader.Read(request.User) is not { } caller || request.Services is not { } services)
        {
            return null;
        }

        var era = McpProtocolEraReader.Read(request.JsonRpcRequest.Context?.ProtocolVersion);
        return new RecordedCall(
            McpCallContext.Of(caller, era), services.GetRequiredService<McpCallRecorder>(), services.GetRequiredService<McpCurrentCall>());
    }

    private sealed record RecordedCall(McpCallContext Context, McpCallRecorder Recorder, McpCurrentCall Current);
}
