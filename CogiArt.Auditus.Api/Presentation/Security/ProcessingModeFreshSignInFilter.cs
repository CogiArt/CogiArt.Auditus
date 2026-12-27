// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>Asks for a fresh sign-in when a change of the processing mode lets more content reach the AI.</summary>
/// <param name="gate">Decides whether the step may go on</param>
/// <param name="mediator">Tells what the change would send</param>
public sealed class ProcessingModeFreshSignInFilter(AuditusHouseProofGate gate, IMediator mediator) : IAsyncActionFilter
{
    private const string AccountArgument = "id";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var input = context.ActionArguments.Values.OfType<ProcessingModeInput>().Single();
        var query = new ProcessingModeSendsMoreToAiQuery(
            (Guid)context.ActionArguments[AccountArgument]!, input.Mode!.Value, input.IncludeBotMessages);
        if (await mediator.Send(query, context.HttpContext.RequestAborted)
            && await gate.NewDestinationRefusalAsync(context.HttpContext) is { } status)
        {
            context.Result = new StatusCodeResult(status);
            return;
        }

        await next();
    }
}
