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
/// The settings of the built-in Microsoft sign-in ("Erweitert" on the settings page): read whether it is ready, enter an own
/// application id or go back to the standard. Both writes need an unrestricted session with a fresh sign-in. A body over
/// <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/microsoft-sign-in/settings")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class MicrosoftSignInSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<MicrosoftSignInSettingsSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetMicrosoftSignInSettingsQuery(), cancellationToken);

    /// <response code="204">Stored; the id applies at once.</response>
    /// <response code="400">The id is missing or malformed; nothing changed.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Set([FromBody] MicrosoftSignInSettingsInput input, CancellationToken cancellationToken) =>
        await mediator.Send(new SetMicrosoftSignInClientIdCommand(input.ClientId), cancellationToken) == SetMicrosoftSignInClientIdResult.Saved
            ? NoContent()
            : BadRequest();

    /// <response code="204">The standard applies again (also when no own id was stored).</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken)
    {
        await mediator.Send(new ResetMicrosoftSignInClientIdCommand(), cancellationToken);
        return NoContent();
    }
}
