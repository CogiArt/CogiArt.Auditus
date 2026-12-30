// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// The owner's side of the assistant's actions; none of them involves a model. <c>POST actions/{pendingId}/confirm</c> runs the open
/// card when it has that id (once: a second confirm finds no open card, 404 ActionNotOpen); <c>DELETE actions/{pendingId}</c> drops it
/// (204, also when it was no longer open); <c>POST actions/log/{logId}/undo</c> runs the inverse of an audit entry (404 ActionNotFound,
/// 409 NotUndoable or ChangedMeanwhile, 500 Failed, 403 with the restricted mark when a session restricted to the
/// recovery way may not undo it; a confirm it may not run answers 200 with the outcome Refused and recoveryRestricted); <c>GET actions/waiting</c> says kind and end of the card that waits for a yes (204 without one), for a bell outside Auditus;
/// a yes or an undo from a page of several apps of a change that needs the own page (<c>AssistantActionClassTable.NeedsOwnPage</c>) is
/// 403 with the own-page mark, and the card stays open;
/// <c>GET actions</c> lists the audit of the retention time, newest first. Answers
/// carry codes, kinds, values of the fixed domain and the topics of the notes read by id, never an exception text. The guard header
/// and the session are checked before this code runs.
/// </summary>
/// <param name="mediator">Dispatches the audit query</param>
/// <param name="actions">Confirms, cancels and undoes actions</param>
/// <param name="pending">Holds the one open card</param>
[ApiController]
[Route("api/assistant/actions")]
public sealed class AssistantActionsController(
    IMediator mediator, IAssistantActionService actions, IPendingAssistantActionStore pending) : ControllerBase
{
    [HttpPost("{pendingId:guid}/confirm")]
    [KcWrite(KcWriteKind.Ordinary)]
    [NoFormValueProviders]
    public async Task<IActionResult> Confirm(Guid pendingId, CancellationToken cancellationToken)
    {
        var confirmed = await actions.ConfirmAsync(pendingId, AssistantActionOrigin.ConfirmIcon, cancellationToken);
        if (confirmed is null)
        {
            return NotFound(new AssistantActionErrorAnswer(AssistantActionErrorCode.ActionNotOpen));
        }

        if (confirmed.Result.OwnPageOnly)
        {
            return OwnPageOnly();
        }

        return confirmed.Result.Outcome == AssistantActionOutcome.Failed
            ? StatusCode(StatusCodes.Status500InternalServerError, new AssistantActionErrorAnswer(AssistantActionErrorCode.Failed))
            : Ok(AssistantActionAnswer.From(confirmed.Result, confirmed.Notes));
    }

    [HttpDelete("{pendingId:guid}")]
    [KcWrite(KcWriteKind.Ordinary)]
    public IActionResult Cancel(Guid pendingId)
    {
        actions.Cancel(pendingId);
        return NoContent();
    }

    [HttpPost("log/{logId:guid}/undo")]
    [KcWrite(KcWriteKind.Ordinary)]
    [NoFormValueProviders]
    public async Task<IActionResult> Undo(Guid logId, CancellationToken cancellationToken)
    {
        var undone = await actions.UndoAsync(logId, cancellationToken);
        if (undone is null)
        {
            return NotFound(new AssistantActionErrorAnswer(AssistantActionErrorCode.ActionNotFound));
        }

        if (undone.Result.OwnPageOnly)
        {
            return OwnPageOnly();
        }

        if (undone.Result.RecoveryRestricted)
        {
            Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (undone.Result.VoiceAtHouse)
        {
            return Conflict(new AssistantActionErrorAnswer(AssistantActionErrorCode.VoiceChosenInSharedSettings));
        }

        return undone.Result.Outcome switch
        {
            AssistantActionOutcome.Executed => Ok(AssistantActionAnswer.From(undone.Result, undone.Notes) with { CanUndo = false }),
            AssistantActionOutcome.ChangedMeanwhile => Conflict(new AssistantActionErrorAnswer(AssistantActionErrorCode.ChangedMeanwhile)),
            AssistantActionOutcome.Refused => Conflict(new AssistantActionErrorAnswer(AssistantActionErrorCode.NotUndoable)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new AssistantActionErrorAnswer(AssistantActionErrorCode.Failed)),
        };
    }

    [HttpGet("waiting")]
    public IActionResult Waiting() => pending.Current() is { } open
        ? Ok(new AssistantWaitingAction(open.Kind, open.ExpiresUtc))
        : NoContent();

    private IActionResult OwnPageOnly()
    {
        Response.Headers[KcFreshSignIn.HeaderName] = KcFreshSignIn.OwnPageValue;
        return StatusCode(StatusCodes.Status403Forbidden);
    }

    [HttpGet]
    public Task<IReadOnlyList<AssistantActionLogItem>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListAssistantActionsQuery(), cancellationToken);
}
