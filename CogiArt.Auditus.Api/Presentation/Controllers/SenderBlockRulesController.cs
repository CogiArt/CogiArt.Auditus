// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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
/// The owner's sender block rules: mail of such a sender (optionally only with a subject phrase) never becomes a note and never reaches
/// a model; the mailbox is not touched. A rule is made from a mail note (the server takes the sender from the stored reference) or
/// typed in on the settings page (route "by-sender", the sender parsed strictly). A rule that a broader one already covers is refused
/// and names that rule; a stored rule takes over the narrower rules it covers and says how many. A write body over
/// <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a refused rule is a 400 with the key of the
/// field (nothing of the body repeated), a full list a 409, an unknown note or rule a 404. Every write needs an unrestricted session:
/// a session of the recovery way must not hide mail.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/sender-block-rules")]
public sealed class SenderBlockRulesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SenderBlockRuleSummary>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListSenderBlockRulesQuery(), cancellationToken);

    [HttpPost]
    [KcWrite(KcWriteKind.OwnPage)]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Add([FromBody] SenderBlockRuleInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddSenderBlockRuleCommand(input), cancellationToken);
        return CreatedOrRefused(result, SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.SenderNotValid);
    }

    [HttpPost("by-sender")]
    [KcWrite(KcWriteKind.OwnPage)]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> AddBySender([FromBody] SenderBlockOwnerRuleInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddOwnerSenderBlockRuleCommand(input), cancellationToken);
        return CreatedOrRefused(result, SenderBlockErrorTexts.SenderKey, SenderBlockErrorTexts.SenderInputNotValid);
    }

    [HttpPut("{id:guid}")]
    [KcWrite(KcWriteKind.OwnPage)]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SenderBlockRuleSubjectInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateSenderBlockRuleCommand(id, input), cancellationToken);
        return result.Outcome == SenderBlockWriteOutcome.Saved
            ? Ok(new SenderBlockSavedResponse(null, result.MergedCount))
            : Refused(result, SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.SenderNotValid);
    }

    [HttpDelete("{id:guid}")]
    [KcWrite(KcWriteKind.OwnPage)]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new DeleteSenderBlockRuleCommand(id), cancellationToken) ? NoContent() : NotFound();

    private IActionResult CreatedOrRefused(SenderBlockWriteResult result, string senderKey, string senderNotValidText) =>
        result.Outcome == SenderBlockWriteOutcome.Saved
            ? StatusCode(StatusCodes.Status201Created, new SenderBlockSavedResponse(result.Rule, result.MergedCount))
            : Refused(result, senderKey, senderNotValidText);

    private IActionResult Refused(SenderBlockWriteResult result, string senderKey, string senderNotValidText)
    {
        switch (result.Outcome)
        {
            case SenderBlockWriteOutcome.NotFound:
                return NotFound();
            case SenderBlockWriteOutcome.LimitReached:
                return Conflict();
            case SenderBlockWriteOutcome.NotAMailNote:
                ModelState.AddModelError(SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.NotAMailNote);
                break;
            case SenderBlockWriteOutcome.ForgedSender:
                ModelState.AddModelError(SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.ForgedSender);
                break;
            case SenderBlockWriteOutcome.SenderNotValid:
                ModelState.AddModelError(senderKey, senderNotValidText);
                break;
            case SenderBlockWriteOutcome.DomainOfKnownService:
                ModelState.AddModelError(SenderBlockErrorTexts.WholeDomainKey, SenderBlockErrorTexts.DomainOfKnownService);
                break;
            case SenderBlockWriteOutcome.AlreadyExists:
                ModelState.AddModelError(SenderBlockErrorTexts.SubjectPhraseKey, SenderBlockErrorTexts.AlreadyExists);
                break;
            case SenderBlockWriteOutcome.CoveredByRule:
                ModelState.AddModelError(SenderBlockErrorTexts.CoveredByKey, SenderBlockErrorTexts.CoveredBy);
                break;
            default:
                throw new UnreachableException();
        }

        var problem = ProblemDetailsFactory.CreateValidationProblemDetails(HttpContext, ModelState);
        if (result.CoveringRule is { } covering)
        {
            problem.Extensions[SenderBlockErrorTexts.CoveringRuleExtension] = covering;
        }

        return BadRequest(problem);
    }
}
