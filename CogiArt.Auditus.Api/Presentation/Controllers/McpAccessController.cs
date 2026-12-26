// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// Auditus' main switch of the MCP access for external AI tools: read it and set it. The tokens themselves (create, list, revoke) are
/// the library's routes below <c>api/mcp/</c>; this route lies outside them so it never collides with the library's settings route. The
/// owner's session is required; an MCP token is never accepted here. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is
/// refused with 413 before it is read. A refusal carries the name of the result and nothing else.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/mcp-access")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class McpAccessController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<McpSettingsSummary> GetSettings(CancellationToken cancellationToken) =>
        mediator.Send(new GetMcpSettingsQuery(), cancellationToken);

    /// <response code="204">Stored.</response>
    /// <response code="409"><c>DisabledByConfiguration</c>: the installation's configuration forbids MCP;
    /// <c>NotAvailableInInternetMode</c>: the installation runs in the internet mode.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> UpdateSettings([FromBody] McpSettingsInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateMcpSettingsCommand(input), cancellationToken);
        return result == UpdateMcpSettingsResult.Updated ? NoContent() : Conflict(new McpRefusal(result.ToString()));
    }
}
