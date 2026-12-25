// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// The proof step of the AI provider writes: a request that leaves the provider switched off passes, every other one passes the gate.
/// A stored key switches a provider on, whatever the flag says.
/// </summary>
/// <param name="gate">Decides whether the step may go on</param>
public sealed class HouseProofFilter(AuditusHouseProofGate gate) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!LeavesTheProviderOff(context.ActionArguments.Values) && await gate.RefusalAsync(context.HttpContext) is { } status)
        {
            context.Result = new StatusCodeResult(status);
            return;
        }

        await next();
    }

    private static bool LeavesTheProviderOff(ICollection<object?> arguments) =>
        arguments.OfType<LlmProviderCreateInput>().Any(input => !input.IsEnabled && string.IsNullOrWhiteSpace(input.ApiKey))
        || arguments.OfType<LlmProviderUpdateInput>().Any(input =>
            !input.IsEnabled && (input.ClearApiKey || string.IsNullOrWhiteSpace(input.ApiKey)));
}
