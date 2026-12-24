// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Tells the exception handler which exceptions are refusals and not mistakes of the server: a request the server refuses on its own
/// (a body over its limit, a malformed request) is answered with the status code of the refusal (for example 413), and a change of the
/// access data whose read state moved (<see cref="AccessDataMovedException"/>) with 409 and the problem member
/// <see cref="ProblemCodes.Member"/>. Neither is logged as an unhandled exception. Every other exception stays a 500 and is logged.
/// </summary>
public static class RequestErrorHandlingSetup
{
    public static IServiceCollection AddAuditusRequestErrorHandling(this IServiceCollection services) =>
        services
            .Configure<ExceptionHandlerOptions>(options =>
            {
                options.StatusCodeSelector = exception => exception switch
                {
                    BadHttpRequestException refusal => refusal.StatusCode,
                    AccessDataMovedException => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status500InternalServerError,
                };
                options.SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException or AccessDataMovedException;
            })
            .Configure<ProblemDetailsOptions>(options => options.CustomizeProblemDetails = context =>
            {
                var exception = context.Exception ?? context.HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error;
                if (exception is AccessDataMovedException)
                {
                    context.ProblemDetails.Extensions[ProblemCodes.Member] = ProblemCodes.AccessDataMoved;
                }
            });
}
