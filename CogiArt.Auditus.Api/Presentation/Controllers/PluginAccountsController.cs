// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.SetupPlaybooks;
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
/// Channel plugin accounts: create one from the field values of its plugin, and replace its secret fields. Values are accepted, never
/// returned; error bodies name at most the key of a field, never a value or text of the plugin. Listing, testing, deleting, the mode,
/// the preview and the bot switch use the source-account routes. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused
/// with 413 before it is read; a Retry-After is at most <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/plugin-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class PluginAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Created, notify-only. Body: <c>id</c>, <c>displayName</c>.</response>
    /// <response code="400">A value or the name is refused. Body: <c>field</c> (the key to blame, or null). Nothing ran.</response>
    /// <response code="404">The plugin is not installed, switched off or no longer readable.</response>
    /// <response code="409">This user already has an account of this plugin.</response>
    /// <response code="424">The plugin's check refused the credential or the user.</response>
    /// <response code="429">The server rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">The server could not be used or the plugin failed.</response>
    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HouseProof]
    [RefusedToEmergencyLink]
    [HttpPost]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Create([FromBody] PluginAccountInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreatePluginAccountCommand(input), cancellationToken);
        if (outcome.Result == CreatePluginAccountResult.Created)
        {
            recorder.AccountSaved(SourceKind.Plugin);
        }

        return outcome.Result switch
        {
            CreatePluginAccountResult.Created => StatusCode(StatusCodes.Status201Created, outcome.Created),
            CreatePluginAccountResult.Invalid => BadRequest(new PluginAccountRefusal(outcome.Field)),
            CreatePluginAccountResult.PluginMissing => NotFound(),
            CreatePluginAccountResult.AlreadyExists => Conflict(),
            CreatePluginAccountResult.CredentialRefused => StatusCode(StatusCodes.Status424FailedDependency),
            CreatePluginAccountResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            _ => StatusCode(StatusCodes.Status502BadGateway),
        };
    }

    /// <response code="204">Replaced: flag and last error cleared, cursors and notes kept.</response>
    /// <response code="400">A value is refused or a non-secret field was given. Body: <c>field</c>.</response>
    /// <response code="404">No account has this id, or its plugin is missing, switched off or unreadable.</response>
    /// <response code="409">The account is not a channel plugin account.</response>
    /// <response code="422">The credential belongs to another user; nothing changed.</response>
    /// <response code="424">The plugin's check refused the credential.</response>
    /// <response code="429">The server rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">The server could not be used or the plugin failed.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HouseProof]
    [HttpPut("{id:guid}/secret")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> ReplaceSecret(Guid id, [FromBody] PluginSecretInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ReplacePluginAccountSecretCommand(id, input), cancellationToken);
        return outcome.Result switch
        {
            ReplacePluginSecretResult.Replaced => NoContent(),
            ReplacePluginSecretResult.Invalid => BadRequest(new PluginAccountRefusal(outcome.Field)),
            ReplacePluginSecretResult.UnknownAccount or ReplacePluginSecretResult.PluginMissing => NotFound(),
            ReplacePluginSecretResult.NotPluginAccount => Conflict(),
            ReplacePluginSecretResult.WrongUser => UnprocessableEntity(),
            ReplacePluginSecretResult.CredentialRefused => StatusCode(StatusCodes.Status424FailedDependency),
            ReplacePluginSecretResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            _ => StatusCode(StatusCodes.Status502BadGateway),
        };
    }

    private StatusCodeResult TooManyRequests(int? retryAfterSeconds)
    {
        if (retryAfterSeconds is { } seconds)
        {
            Response.Headers.RetryAfter = Math.Clamp(seconds, 0, SecretRequestLimits.MaxRetryAfterSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
