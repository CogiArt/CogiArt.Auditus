// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
/// The owner's notification settings and the pairing with the owner's own bot. The settings route takes the bot token in its body
/// (limited like every secret route, never returned): a refused field is a 400 with the field key, a bot service that cannot be asked
/// is a 424. The language route changes the message language alone (the UI sends it when the owner changes the profile language);
/// it carries no secret and no recipient, so it needs no fresh sign-in and is taken from a page of several apps too; it takes this one
/// member and refuses any other (400), and a language outside the four is a 400. The pairing routes
/// do not need a ready channel (a rejected token or an unreachable chat is paired again): start answers the link with the one-time
/// code (409 without a bot), check looks once (409 while another look runs), confirm takes no value and
/// stores the chat the server itself found (409 when none was found or the window ended), cancel and removing the recipient answer
/// 204. The test message answers how the delivery ended, 409 when the channel is not ready and 429 with Retry-After during its
/// cooldown. The open list shows kinds and counts only. A write route needs the owner session and the request header like every
/// route of this API.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/owner-notifications")]
public sealed class OwnerNotificationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("settings")]
    public Task<OwnerNotificationSettingsSummary> GetSettings(CancellationToken cancellationToken) =>
        mediator.Send(new GetOwnerNotificationSettingsQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut("settings")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(OwnerNotificationRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> UpdateSettings([FromBody] OwnerNotificationSettingsInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateOwnerNotificationSettingsCommand(input, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return result switch
        {
            UpdateOwnerNotificationSettingsResult.Updated => NoContent(),
            UpdateOwnerNotificationSettingsResult.LanguageRefused =>
                Refused(OwnerNotificationErrorTexts.LanguageKey, OwnerNotificationErrorTexts.LanguageNotAllowed),
            UpdateOwnerNotificationSettingsResult.BotTokenRefused =>
                Refused(OwnerNotificationErrorTexts.BotTokenKey, OwnerNotificationErrorTexts.BotTokenNotAccepted),
            _ => StatusCode(StatusCodes.Status424FailedDependency, new OwnerNotificationFailure(OwnerNotificationErrorTexts.BotUnreachable)),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("language")]
    [KcWrite(KcWriteKind.Ordinary)]
    [RequestSizeLimit(OwnerNotificationRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> UpdateLanguage([FromBody] OwnerNotificationLanguageInput input, CancellationToken cancellationToken)
    {
        var stored = await mediator.Send(new UpdateOwnerNotificationLanguageCommand(input), cancellationToken);
        return stored ? NoContent() : Refused(OwnerNotificationErrorTexts.LanguageKey, OwnerNotificationErrorTexts.LanguageNotAllowed);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("pairing")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> StartPairing(CancellationToken cancellationToken)
    {
        var start = await mediator.Send(new StartBotPairingCommand(), cancellationToken);
        return start is null ? Conflict(new OwnerNotificationFailure(OwnerNotificationErrorTexts.NoBot)) : Ok(start);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("pairing/check")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> CheckPairing(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CheckBotPairingCommand(), cancellationToken);
        return result.Busy ? Conflict(new OwnerNotificationFailure(OwnerNotificationErrorTexts.PairingBusy)) : Ok(result.Status);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("pairing/confirm")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> ConfirmPairing(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ConfirmBotPairingCommand(SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return result == ConfirmBotPairingResult.Confirmed
            ? NoContent()
            : Conflict(new OwnerNotificationFailure(OwnerNotificationErrorTexts.NothingReceived));
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("pairing")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> CancelPairing(CancellationToken cancellationToken)
    {
        await mediator.Send(new CancelBotPairingCommand(), cancellationToken);
        return NoContent();
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("recipient")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> RemoveRecipient(CancellationToken cancellationToken)
    {
        await mediator.Send(new RemoveBotRecipientCommand(SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return NoContent();
    }

    [HttpPost("test")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> SendTest(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SendTestNotificationCommand(), cancellationToken);
        switch (result.State)
        {
            case SendTestNotificationState.Sent:
                return Ok(new OwnerNotificationTestAnswer(result.Outcome!.Value));
            case SendTestNotificationState.NotReady:
                return Conflict(new OwnerNotificationFailure(OwnerNotificationErrorTexts.NotReady));
            default:
                Response.Headers.RetryAfter = (result.RetryAfterSeconds ?? 0).ToString(CultureInfo.InvariantCulture);
                return StatusCode(StatusCodes.Status429TooManyRequests, new OwnerNotificationFailure(OwnerNotificationErrorTexts.Cooldown));
        }
    }

    [HttpGet("open")]
    public Task<OwnerNotificationOverview> ListOpen(CancellationToken cancellationToken) =>
        mediator.Send(new ListOpenOwnerNotificationsQuery(), cancellationToken);

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
