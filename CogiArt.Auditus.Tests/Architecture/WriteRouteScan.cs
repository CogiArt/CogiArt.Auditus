// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Api.Presentation.Vault;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Finds every write route (POST, PUT, DELETE, PATCH) of the controllers by reflection and resolves its policies with the real
/// registration of the session (<see cref="SessionAuthenticationSetup.AddAuditusSession"/>), so a route counts as guarded only when a
/// policy really contains <see cref="UnrestrictedSessionRequirement"/>, whatever its name. The vault's device policy is registered too, so
/// a device route resolves; it never counts as unrestricted. The routes of the CogiArt.Common library are read from the endpoints that
/// <see cref="CogiArtCommonSetup.MapAuditusCogiArtCommon"/> really maps (with the policies its kind mapping attaches, and the library's MCP
/// token policy on <c>POST mcp</c>), on an application that is built but never started; their policies are resolved by that application. What it does not see (re-review 2026-12-06): verbs given by <c>[AcceptVerbs]</c> or a
/// <c>[Route]</c> on an action without an HTTP method attribute, actions a controller inherits (only <c>DeclaredOnly</c> methods are
/// read), GET routes with a side effect, and other endpoints outside the controllers and the library (any other <c>Map*</c> call).
/// A new route of such a form needs its own check.
/// </summary>
public static partial class WriteRouteScan
{
    private const string RouteValue = "00000000-0000-0000-0000-000000000001";
    private static readonly string[] WriteMethods = ["POST", "PUT", "DELETE", "PATCH"];

    public static IReadOnlyList<WriteRoute> Routes { get; } = Scan();

    /// <returns>The path of a template with a fixed GUID for every route value</returns>
    public static string PathOf(WriteRoute route) => "/" + RouteParameter().Replace(route.Template, RouteValue);

    private static List<WriteRoute> Scan()
    {
        using var services = new ServiceCollection().AddLogging().AddAuditusSession().AddAuditusVaultDeviceAuth().BuildServiceProvider();
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var routes = new List<WriteRoute>();
        foreach (var controller in typeof(SessionAuthenticationSetup).Assembly.GetTypes()
                     .Where(type => type is { IsAbstract: false, IsClass: true } && typeof(ControllerBase).IsAssignableFrom(type)))
        {
            var prefix = controller.GetCustomAttribute<RouteAttribute>(inherit: true)?.Template ?? string.Empty;
            var controllerAuthorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
            var controllerAnonymous = controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null;
            foreach (var action in controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var anonymous = controllerAnonymous || action.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
                var policyNames = controllerAuthorize.Concat(action.GetCustomAttributes<AuthorizeAttribute>())
                    .Select(attribute => attribute.Policy)
                    .OfType<string>()
                    .ToList();
                var unrestricted = IsUnrestricted(policies, policyNames);
                var freshSignIn = Requires<FreshSignInRequirement>(policies, policyNames);
                var refusesEmergencyLink = action.GetCustomAttribute<RefusedToEmergencyLinkAttribute>() is not null;
                var conditional = action.GetCustomAttributes().OfType<IConditionalFreshSignInStep>().Any();
                foreach (var http in action.GetCustomAttributes<HttpMethodAttribute>())
                {
                    var template = string.IsNullOrEmpty(http.Template) ? prefix : $"{prefix}/{http.Template}";
                    routes.AddRange(http.HttpMethods
                        .Where(method => WriteMethods.Contains(method, StringComparer.Ordinal))
                        .Select(method => new WriteRoute(method, template, anonymous, unrestricted, refusesEmergencyLink, freshSignIn, conditional)));
                }
            }
        }

        routes.AddRange(LibraryRoutes());
        return routes;
    }

    private static IEnumerable<WriteRoute> LibraryRoutes()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddAuditusSession().AddAuditusVaultDeviceAuth();
        builder.Services.AddAuditusCogiArtCommon(builder.Configuration);
        builder.Services.AddScoped(_ => Substitute.For<ISignInAppSessions>());
        using var app = builder.Build();
        app.MapAuditusCogiArtCommon();
        var policies = app.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var routes = new List<WriteRoute>();
        foreach (var endpoint in ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>())
        {
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var policyNames = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).OfType<string>().ToList();
            var unrestricted = IsUnrestricted(policies, policyNames);
            var freshSignIn = Requires<FreshSignInRequirement>(policies, policyNames);
            var template = endpoint.RoutePattern.RawText?.TrimStart('/') ?? string.Empty;
            var conditional = endpoint.Metadata.GetMetadata<IConditionalFreshSignInStep>() is not null;
            routes.AddRange((endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Where(method => WriteMethods.Contains(method, StringComparer.Ordinal))
                .Select(method => new WriteRoute(method, template, anonymous, unrestricted, KcEndpointKindPolicies.ClosedToEmergencyLink(endpoint), freshSignIn, conditional)));
        }

        return routes;
    }

    private static bool IsUnrestricted(IAuthorizationPolicyProvider policies, IEnumerable<string> policyNames) =>
        Requires<UnrestrictedSessionRequirement>(policies, policyNames);

    private static bool Requires<TRequirement>(IAuthorizationPolicyProvider policies, IEnumerable<string> policyNames)
        where TRequirement : IAuthorizationRequirement =>
        policyNames.Any(name => policies.GetPolicyAsync(name).GetAwaiter().GetResult()!.Requirements.OfType<TRequirement>().Any());

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
