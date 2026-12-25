// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Constants;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Auditus.Api.Presentation.Middleware;

/// <summary>
/// Adds the security headers (and the permissions policy: microphone for the own origin only, camera and location off) to every
/// response just before it starts (so error pages, refusals and files carry them too), and forbids
/// caching of every API answer, because notes and settings are private: an API answer gets <c>Cache-Control: no-store</c>, unless the
/// endpoint already set a value that holds <c>no-store</c> itself (the profile picture's <c>private, no-store</c>); a value without
/// <c>no-store</c> is always replaced. The return page of the sign-in at another app (<c>/from-house</c>) also gets
/// <c>Cross-Origin-Opener-Policy: same-origin</c>, so no other origin keeps a handle on the window that reads the one-time value. Runs first in the pipeline, so the headers are set once.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = SecurityHeaderValues.ContentSecurityPolicy;
            headers.XContentTypeOptions = SecurityHeaderValues.ContentTypeOptions;
            headers.XFrameOptions = SecurityHeaderValues.FrameOptions;
            headers[SecurityHeaderValues.ReferrerPolicyHeaderName] = SecurityHeaderValues.ReferrerPolicy;
            headers[SecurityHeaderValues.PermissionsPolicyHeaderName] = SecurityHeaderValues.PermissionsPolicy;
            if (context.Request.Path.StartsWithSegments(SecurityHeaderValues.SignInReturnPagePath))
            {
                headers[SecurityHeaderValues.OpenerPolicyHeaderName] = SecurityHeaderValues.OpenerPolicy;
            }

            if (ApiPaths.IsApiPath(context.Request.Path) && !ForbidsStoring(headers.CacheControl))
            {
                headers.CacheControl = SecurityHeaderValues.ApiCacheControl;
            }

            return Task.CompletedTask;
        });

        return next(context);
    }

    private static bool ForbidsStoring(StringValues cacheControl) =>
        CacheControlHeaderValue.TryParse(cacheControl.ToString(), out var parsed) && parsed.NoStore;
}
