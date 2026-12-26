// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Api.Presentation.Vault;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Auditus.Api.Presentation.Middleware;

/// <summary>
/// Keeps web pages in the user's browser from changing data through the local API: every request that is not GET, HEAD or OPTIONS
/// needs the custom header (a browser sends a preflight for it, and the API answers no CORS headers), and a request the browser
/// marks as cross-site is refused. Refused requests get 403 with an empty body. Only a GET or HEAD outside <c>/api</c> (a UI page or
/// file; <c>//api/x</c> counts as below <c>/api</c>) is not checked: the UI must load on a top-level navigation from another site, for example a link in a mail. Every write is
/// checked on every path, so a path that routing might still send to a controller cannot skip the header rule. One exception: a POST
/// or DELETE on exactly <c>/mcp</c> (ordinal; <c>/MCP</c>, <c>/mcp/</c>, <c>//mcp</c> are not exempt) needs no custom header, because
/// MCP clients do not send it and must get 401 from the token check instead; cross-site stays 403 there, and an <c>Origin</c> header
/// that is not in <c>Auditus:Mcp:AllowedOrigins</c> is 403. No handler acts on DELETE there: the library's MCP route answers it with 405.
/// A second exception: a POST on exactly <c>/api/app-link/exchange</c> (ordinal) needs no custom header: a linked app calls it without
/// a browser; the route uses no cookie, proves the caller with the link code and refuses every request with an <c>Origin</c> header.
/// The cross-site and the foreign-origin rule stay in front of it.
/// A third exception: a DELETE on exactly <c>/api/app-link/link</c> (ordinal) needs no custom header: with it a linked app ends its
/// own link. It sends only its link token; the route uses no cookie, so a web page has nothing to ride on. The same two rules stay
/// in front of it, and without a valid link token the answer is 401.
/// In the internet mode a write (any method but GET, HEAD and OPTIONS) whose <c>Origin</c> header is present and is not exactly the
/// public origin (one value, compared without regard to case) is 403 as well, on every path; a write without <c>Origin</c> passes this
/// rule. It is a second line for browsers that send no <c>Sec-Fetch-Site</c>, and it adds to the stricter rule of <c>/mcp</c>.
/// An origin of <c>Auditus:Hosting:FrameOrigins</c> passes it as well; what such a page may write the library decides by the kind of
/// the route.
/// The vault's device routes (<see cref="VaultRoutes.IsDevicePath"/>, the exact canonical prefix <c>/api/vault/device</c>) keep the
/// header rule but skip the cross-site and the foreign-origin rule: they accept only a device token in the <c>Authorization</c> header
/// and no cookie, and a browser extension's requests carry its own origin.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="mcpOptions">The section <c>Auditus:Mcp</c>, for the allowed origins of the MCP exception</param>
/// <param name="deployment">The section <c>Auditus:Deployment</c>, for the mode and the public origin</param>
/// <param name="common">The library's options, for the origins of a page that shows several apps</param>
public sealed class RequestGuardMiddleware(
    RequestDelegate next, IOptions<McpOptions> mcpOptions, IOptions<DeploymentOptions> deployment, IOptions<CogiArtCommonOptions> common)
{
    private const string AppLinkExchangePath = "/" + AppLinkRoutes.Exchange;
    private const string AppLinkLeavePath = "/" + AppLinkRoutes.Link;

    public Task InvokeAsync(HttpContext context)
    {
        if (IsUiRead(context.Request))
        {
            return next(context);
        }

        if (VaultRoutes.IsDevicePath(context.Request.Path))
        {
            return !IsReadOnly(context.Request) && !HasRequiredHeader(context.Request) ? Refuse(context) : next(context);
        }

        if (IsCrossSite(context.Request))
        {
            return Refuse(context);
        }

        if (!IsReadOnly(context.Request) && IsForeignOrigin(context.Request))
        {
            return Refuse(context);
        }

        if (IsMcpException(context.Request))
        {
            return McpOriginRule.IsRefused(context.Request, mcpOptions.Value.AllowedOrigins) ? Refuse(context) : next(context);
        }

        if (!IsReadOnly(context.Request) && !IsAppLinkExchange(context.Request) && !IsAppLinkLeave(context.Request)
            && !HasRequiredHeader(context.Request))
        {
            return Refuse(context);
        }

        return next(context);
    }

    private static Task Refuse(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private bool IsForeignOrigin(HttpRequest request)
    {
        if (!deployment.Value.IsInternet || !request.Headers.TryGetValue(HeaderNames.Origin, out var values) || values.Count == 0)
        {
            return false;
        }

        return values.Count != 1
            || (!IsSame(values[0], deployment.Value.NormalizedPublicOrigin)
                && !common.Value.Hosting.FrameOrigins.Any(origin => IsSame(values[0], origin)));
    }

    private static bool IsSame(string? origin, string? allowed) => string.Equals(origin, allowed, StringComparison.OrdinalIgnoreCase);

    private static bool IsUiRead(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !ApiPaths.IsApiPath(request.Path);

    private static bool IsMcpException(HttpRequest request) =>
        McpRoutes.IsExactPath(request.Path) && (HttpMethods.IsPost(request.Method) || HttpMethods.IsDelete(request.Method));

    private static bool IsAppLinkExchange(HttpRequest request) =>
        HttpMethods.IsPost(request.Method) && string.Equals(request.Path.Value, AppLinkExchangePath, StringComparison.Ordinal);

    private static bool IsAppLinkLeave(HttpRequest request) =>
        HttpMethods.IsDelete(request.Method) && string.Equals(request.Path.Value, AppLinkLeavePath, StringComparison.Ordinal);

    private static bool IsReadOnly(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);

    private static bool HasRequiredHeader(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.RequiredHeaderName, out var values)
        && values.Count == 1
        && string.Equals(values[0], RequestGuardHeaders.RequiredHeaderValue, StringComparison.Ordinal);

    private static bool IsCrossSite(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.FetchSiteHeaderName, out StringValues values)
        && values.Any(value => string.Equals(value?.Trim(), RequestGuardHeaders.CrossSiteValue, StringComparison.OrdinalIgnoreCase));
}
