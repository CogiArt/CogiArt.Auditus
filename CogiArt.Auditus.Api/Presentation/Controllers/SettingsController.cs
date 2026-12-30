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
/// Note language and daily token budget, and the schedule of the automatic reading, as the owner changes them in the web UI; the
/// stored values win over the configuration (language and budget from the next pass on, the schedule at the next check of the timer).
/// A session restricted to the recovery way may change the language and keep or lower the budget, never raise it (403 with the
/// restricted mark, like a route of the unrestricted policy). PUT …/note-language/ui-language reports a UI language:
/// the note language follows it until the owner chose a note language himself (204; 400 for a value that is not a short language code). The
/// web UI no longer calls it: it stores its language with PUT api/preferences/language, which runs the same follow.
/// The briefing settings (GET/PUT …/briefing) hold the switch of the briefing sentence and the pause after which the briefing is offered.
/// Changing the briefing settings or the schedule of the automatic reading needs an unrestricted session. Both are ordinary work and
/// are taken from a page of several apps too; each takes its two named members and refuses any other (400). PUT api/settings, which
/// holds the daily token budget, is taken from Auditus' own page only.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<AuditusSettingsSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetAuditusSettingsQuery(), cancellationToken);

    /// <response code="204">Stored.</response>
    /// <response code="403">A session restricted to the recovery way asked for a higher daily token budget; header
    /// <c>X-Auditus-Restricted: recovery</c>, nothing was stored.</response>
    [HttpPut]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Update([FromBody] AuditusSettingsInput input, CancellationToken cancellationToken)
    {
        var restricted = OwnerSessionFeature.Of(HttpContext) is not { RecoveryRestricted: false };
        if (await mediator.Send(new UpdateAuditusSettingsCommand(input, restricted), cancellationToken) == UpdateAuditusSettingsResult.Saved)
        {
            return NoContent();
        }

        Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
        return StatusCode(StatusCodes.Status403Forbidden);
    }

    /// <response code="204">Reported; the note language follows unless the owner chose it himself.</response>
    [HttpPut("note-language/ui-language")]
    [KcWrite(KcWriteKind.Ordinary)]
    public async Task<IActionResult> FollowUiLanguage([FromBody] UiLanguageInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new FollowUiLanguageCommand(input.Language), cancellationToken);
        return NoContent();
    }

    [HttpGet("briefing")]
    public Task<BriefingSettingsSummary> GetBriefing(CancellationToken cancellationToken) =>
        mediator.Send(new GetBriefingSettingsQuery(), cancellationToken);

    /// <response code="204">Stored; the sentence follows from the next distilled note on, the pause at the next briefing read.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("briefing")]
    [KcWrite(KcWriteKind.Ordinary)]
    public async Task<IActionResult> UpdateBriefing([FromBody] BriefingSettingsInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateBriefingSettingsCommand(input), cancellationToken);
        return NoContent();
    }

    [HttpGet("polling")]
    public Task<PollingSettingsSummary> GetPolling(CancellationToken cancellationToken) =>
        mediator.Send(new GetPollingSettingsQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("polling")]
    [KcWrite(KcWriteKind.Ordinary)]
    public async Task<IActionResult> UpdatePolling([FromBody] PollingSettingsInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdatePollingSettingsCommand(input), cancellationToken);
        return NoContent();
    }
}
