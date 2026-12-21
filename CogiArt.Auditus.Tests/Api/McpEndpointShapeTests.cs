// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Pins the endpoints the application maps for MCP through the library: on <c>/mcp</c> exactly one POST endpoint, the SDK's, marked with
/// the library's <see cref="McpEndpointMetadata"/>, and the library's anonymous catch-all behind it that answers every other request
/// (405, or 415 for a POST without JSON); nothing else under that segment, so the SDK's GET, DELETE and legacy SSE routes stay off. No
/// other endpoint of the application carries the metadata.
/// </summary>
[TestFixture]
public class McpEndpointShapeTests
{
    private const string McpSegment = "mcp";

    [Test]
    public void The_application_maps_one_post_endpoint_and_the_library_catch_all_for_mcp()
    {
        using var factory = new AuditusApiFactory();
        var endpoints = factory.Services.GetServices<EndpointDataSource>().SelectMany(source => source.Endpoints).ToList();

        var mcpEndpoints = endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.Trim('/').Equals(McpSegment, StringComparison.OrdinalIgnoreCase) == true
                || endpoint.RoutePattern.RawText?.TrimStart('/').StartsWith(McpSegment + "/", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();

        mcpEndpoints.Count.ShouldBe(2);
        var sdk = mcpEndpoints.Where(endpoint => endpoint.Metadata.GetMetadata<McpEndpointMetadata>() is not null).ShouldHaveSingleItem();
        sdk.Metadata.GetMetadata<HttpMethodMetadata>().ShouldNotBeNull().HttpMethods.ShouldBe([HttpMethods.Post]);
        sdk.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
        var catchAll = mcpEndpoints.Single(endpoint => !ReferenceEquals(endpoint, sdk));
        catchAll.Metadata.GetMetadata<HttpMethodMetadata>().ShouldBeNull();
        catchAll.Metadata.GetMetadata<IAllowAnonymous>().ShouldNotBeNull();
        catchAll.Order.ShouldBeGreaterThan(sdk.Order);
        endpoints.Count(endpoint => endpoint.Metadata.GetMetadata<McpEndpointMetadata>() is not null).ShouldBe(1);
    }
}
