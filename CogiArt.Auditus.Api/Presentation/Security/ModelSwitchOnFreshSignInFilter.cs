// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>Asks for a fresh sign-in when a model that is switched off is to be switched on.</summary>
/// <param name="gate">Decides whether the step may go on</param>
/// <param name="mediator">Tells whether the model is switched off now</param>
public sealed class ModelSwitchOnFreshSignInFilter(AuditusHouseProofGate gate, IMediator mediator) : IAsyncActionFilter
{
    private const string ModelArgument = "modelId";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var input = context.ActionArguments.Values.OfType<LlmModelEnabledInput>().Single();
        if (input.IsEnabled == true
            && await mediator.Send(
                new ModelWouldBeSwitchedOnQuery((string)context.ActionArguments[ModelArgument]!), context.HttpContext.RequestAborted)
            && await gate.NewDestinationRefusalAsync(context.HttpContext) is { } status)
        {
            context.Result = new StatusCodeResult(status);
            return;
        }

        await next();
    }
}
