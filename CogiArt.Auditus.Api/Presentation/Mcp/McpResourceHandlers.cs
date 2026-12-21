// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CogiArt.Auditus.Api.Presentation.Mcp;

/// <summary>
/// Auditus' two resource handlers on the library's MCP server (list the knowledge resources, read one), registered with the SDK next to
/// the library's tool handlers. Each reads the token from the principal of the request (a request without one is refused) and runs
/// through <see cref="McpCallRecorder"/> so exactly one row of the call log is written. An unknown resource is the protocol error
/// ResourceNotFound with a fixed text (the address is never repeated). The knowledge texts are Auditus' own; they are not framed.
/// </summary>
/// <param name="resources">The knowledge resources</param>
/// <param name="recorder">Writes the call log</param>
public sealed class McpResourceHandlers(McpKnowledgeResources resources, McpCallRecorder recorder)
{
    public async ValueTask<ListResourcesResult> ListResourcesAsync(
        RequestContext<ListResourcesRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ResourcesList, report =>
        {
            report.Outcome = McpCallOutcome.Ok;
            return Task.FromResult(new ListResourcesResult { Resources = resources.List().Select(ToResource).ToList() });
        });
    }

    public async ValueTask<ReadResourceResult> ReadResourceAsync(
        RequestContext<ReadResourceRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ResourcesRead, report =>
        {
            var uri = request.Params?.Uri;
            if (!resources.TryRead(uri, out var text))
            {
                report.Outcome = McpCallOutcome.ResourceNotFound;
                throw new McpProtocolException(McpServerTexts.ResourceNotFound, McpErrorCode.ResourceNotFound);
            }

            report.Outcome = McpCallOutcome.Ok;
            report.ResultChars = text.Length;
            return Task.FromResult(new ReadResourceResult
            {
                Contents = [new TextResourceContents { Uri = uri!, MimeType = McpDefaults.KnowledgeMimeType, Text = text }],
            });
        });
    }

    private static McpCallContext ContextOf<TParams>(RequestContext<TParams> request)
    {
        var caller = McpCallerReader.Read(request.User)
            ?? throw new McpProtocolException(McpServerTexts.NotSignedIn, McpErrorCode.InvalidRequest);
        return McpCallContext.Of(caller, McpProtocolEraReader.Read(request.JsonRpcRequest.Context?.ProtocolVersion));
    }

    private static Resource ToResource(McpResourceDescriptor descriptor) => new()
    {
        Uri = descriptor.Uri,
        Name = descriptor.Name,
        Description = descriptor.Description,
        MimeType = descriptor.MimeType,
    };
}
