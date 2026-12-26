// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// The supervisor's view of the linked-device accounts (200 list, memory only) and «Erneut versuchen» for a stopped helper: 204,
/// 404 (unknown to the supervisor, or being removed), 409 <c>{kind: NotStopped}</c>. Needs the owner session like every route.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/linked-device-sessions")]
public sealed class LinkedDeviceSessionsController(IMediator mediator) : ControllerBase
{
    private const string NotStoppedKind = "NotStopped";

    /// <response code="200">One entry per account the supervisor knows; empty after a restart until its first tick.</response>
    [HttpGet]
    public Task<IReadOnlyList<LinkedDeviceSessionSnapshot>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListLinkedDeviceSessionsQuery(), cancellationToken);

    /// <response code="204">The helper may start again at the next tick.</response>
    /// <response code="404">The supervisor does not know the account.</response>
    /// <response code="409">Body <c>{ kind: NotStopped }</c>: the helper's restarts were not stopped.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("{accountId:guid}/restart")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Restart(Guid accountId, CancellationToken cancellationToken) =>
        await mediator.Send(new RestartLinkedDeviceHelperCommand(accountId), cancellationToken) switch
        {
            RestartHelperResult.Restarted => NoContent(),
            RestartHelperResult.UnknownAccount => NotFound(),
            _ => Conflict(new HelperRestartRefusal(NotStoppedKind)),
        };
}
