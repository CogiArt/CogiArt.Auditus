// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every route that answers GET and whose handler is not Auditus' own (CogiArt.Common or the framework) asks for the owner session,
/// or stands on the list below with the reason. The route table of the running application is read for each kind of installation.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LibraryGetRouteGuardTests
{
    private const string Local = "local";
    private const string Lan = "lan";
    private const string Internet = "internet";
    private const string AnyMethod = "*";
    private const string LanListener = "http://0.0.0.0:5080";
    private const string LanAllowedHosts = "auditus.lan;localhost";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string LinkToken = "link token only: a linked app reads what the owner shares with it";

    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["GET api/app-link/sign-in/source"] = "anonymous: the sign-in page shows the name of the linked app before anyone is signed in",
        ["GET api/app-link/sign-in/apps"] =
            "anonymous for the framework: the route asks for the session itself, 401 without one and 403 to a restricted one",
        ["GET api/app-link/sections/ai-providers"] = LinkToken,
        ["GET api/app-link/sections/apps"] = LinkToken,
        ["GET api/app-link/sections/conversation-retention"] = LinkToken,
        ["GET api/app-link/sections/profile"] = LinkToken,
        ["GET api/app-link/sections/speech"] = LinkToken,
        ["GET api/app-link/sections/speech-glossary"] = LinkToken,
        ["GET health"] = "anonymous: liveness check without owner data",
        ["GET {*path:nonfile}"] = "anonymous: the start page of the user interface, which shows the sign-in",
        ["* mcp"] = "anonymous: refuses every method the MCP endpoint does not take and reaches no data",
    };

    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-library-routes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(Path.Combine(_folder, UiHosting.IndexFile), "<html></html>");
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [TestCase(Local)]
    [TestCase(Lan)]
    [TestCase(Internet)]
    public async Task Every_library_get_route_requires_the_owner_or_is_listed_with_a_reason(string installation)
    {
        using var factory = Start(installation);

        var routes = await LibraryGetRoutesAsync(factory);

        routes.ShouldContain(route => route.RequiresOwner);
        routes.Where(route => !route.RequiresOwner).Select(route => route.Name).Except(Exceptions.Keys).ShouldBeEmpty();
    }

    [Test]
    public async Task Every_listed_exception_exists_and_does_not_require_the_owner()
    {
        using var factory = Start(Local);

        var routes = await LibraryGetRoutesAsync(factory);

        routes.Where(route => !route.RequiresOwner).Select(route => route.Name).ShouldBe(Exceptions.Keys, ignoreOrder: true);
    }

    private AuditusApiFactory Start(string installation) => new(uiRootPath: _folder, settings: installation switch
    {
        Lan => new Dictionary<string, string?>
        {
            [DeploymentDefaults.UrlsKey] = LanListener,
            [DeploymentDefaults.AllowedHostsKey] = LanAllowedHosts,
        },
        Internet => InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork),
        _ => null,
    });

    private static async Task<List<(string Name, bool RequiresOwner)>> LibraryGetRoutesAsync(AuditusApiFactory factory)
    {
        var routes = new List<(string, bool)>();
        foreach (var endpoint in factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            var method = methods is { Count: > 0 } ? methods.FirstOrDefault(HttpMethods.IsGet) : AnyMethod;
            if (method is null || IsOwnHandler(endpoint))
            {
                continue;
            }

            routes.Add(($"{method} {endpoint.RoutePattern.RawText!.TrimStart('/')}", await RequiresOwnerAsync(factory, endpoint)));
        }

        return routes;
    }

    private static bool IsOwnHandler(RouteEndpoint endpoint)
    {
        var handler = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly
            ?? endpoint.Metadata.GetMetadata<System.Reflection.MethodInfo>()?.DeclaringType?.Assembly
            ?? endpoint.RequestDelegate!.Method.DeclaringType!.Assembly;
        return handler == typeof(Program).Assembly;
    }

    private static async Task<bool> RequiresOwnerAsync(AuditusApiFactory factory, RouteEndpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return false;
        }

        var provider = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await AuthorizationPolicy.CombineAsync(provider, endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>())
            ?? await provider.GetFallbackPolicyAsync();
        if (policy is null || !policy.Requirements.OfType<DenyAnonymousAuthorizationRequirement>().Any())
        {
            return false;
        }

        var defaultScheme = await factory.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync();
        IEnumerable<string?> schemes = policy.AuthenticationSchemes.Count > 0 ? policy.AuthenticationSchemes : [defaultScheme?.Name];
        return schemes.All(scheme => scheme == CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
