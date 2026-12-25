// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every route whose handler is not Auditus' own (CogiArt.Common or the framework), every method of it, called through the real pipeline
/// with a session restricted to the recovery way (a recovery code, an emergency link): it answers 403, or it stands on the list below with
/// the reason. The route table of the running application is read, so a new library route is noticed.
/// </summary>
[TestFixture]
[NonParallelizable]
public partial class LibraryRouteRestrictedSessionApiTests
{
    private const string RestrictSql = "UPDATE owner_session SET recovery_restricted = true";
    private const string SessionStillHoldsPath = "/api/notes";
    private const string RouteValue = "00000000-0000-0000-0000-000000000001";
    private const string CatchAllValue = "start";
    private const string LanListener = "http://0.0.0.0:5080";
    private const string LanAllowedHosts = "auditus.lan;localhost";
    private const string ProxyNetwork = "172.30.0.0/24";

    private const string Reading =
        "reading stays open: the library marks the route for a restricted session (its RecoveryRestrictionRouteGuardTests: read and work)";
    private const string LinkedAppsReading =
        "the list of linked apps, never a code or a token (docs/api.md: owner session, also restricted; marked by the library)";
    private const string Anonymous = "anonymous: needs no session at all (LibraryGetRouteGuardTests, UnrestrictedRouteGuardTests)";
    private const string LinkToken = "link token only: no session of any kind reaches it";
    private const string McpOff = "MCP token only, and nothing is there while the owner's switch is off";
    private const string DisplayPreference = "a display choice of the owner (UnrestrictedRouteGuardTests: DisplayPreference)";
    private const string NormalWork = "normal work kept open (UnrestrictedRouteGuardTests: NormalWork)";
    private const string Additive = "adds something new (UnrestrictedRouteGuardTests: Additive)";
    private const string NothingToAgree =
        "nothing ever waits or can be taken back in Auditus (UnrestrictedRouteGuardTests: NothingToAgree); refused to an emergency link";

    private static readonly string[] EveryMethod = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    private static readonly Dictionary<string, (HttpStatusCode? Status, string Reason)> OpenToBoth = new(StringComparer.Ordinal)
    {
        ["GET health"] = (null, Anonymous),
        ["HEAD health"] = (null, Anonymous),
        ["GET {*path:nonfile}"] = (null, Anonymous),
        ["HEAD {*path:nonfile}"] = (null, Anonymous),
        ["GET api/app-link/sign-in/source"] = (null, Anonymous),
        ["POST api/app-link/exchange"] = (null, Anonymous),
        ["POST api/app-link/sign-in/start"] = (null, Anonymous),
        ["POST api/app-link/sign-in/finish"] = (null, Anonymous),
        ["POST api/app-link/sign-in/once"] = (null, Anonymous),
        ["GET api/app-link/sections/ai-providers"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["GET api/app-link/sections/apps"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["GET api/app-link/sections/profile"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["GET api/app-link/sections/speech"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["GET api/app-link/sections/speech-glossary"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["DELETE api/app-link/link"] = (HttpStatusCode.Unauthorized, LinkToken),
        ["POST mcp/"] = (HttpStatusCode.NotFound, McpOff),
        ["GET mcp"] = (HttpStatusCode.NotFound, McpOff),
        ["POST mcp"] = (HttpStatusCode.NotFound, McpOff),
        ["PUT mcp"] = (HttpStatusCode.NotFound, McpOff),
        ["PATCH mcp"] = (HttpStatusCode.NotFound, McpOff),
        ["DELETE mcp"] = (HttpStatusCode.NotFound, McpOff),
        ["GET api/preferences"] = (null, Reading),
        ["GET api/speech/settings"] = (null, Reading),
        ["GET api/speech/status"] = (null, Reading),
        ["GET api/speech/glossary"] = (null, Reading),
        ["GET api/speech/voice"] = (null, Reading),
        ["GET api/mcp/settings"] = (null, Reading),
        ["GET api/mcp/tokens"] = (null, Reading),
        ["GET api/app-link/clients"] = (null, LinkedAppsReading),
        ["PUT api/preferences/theme"] = (null, DisplayPreference),
        ["PUT api/preferences/language"] = (null, DisplayPreference),
        ["POST api/speech/transcribe"] = (null, NormalWork),
        ["POST api/speech/synthesize"] = (null, NormalWork),
        ["POST api/speech/glossary"] = (null, Additive),
    };

    private static readonly Dictionary<string, (HttpStatusCode? Status, string Reason)> OpenToRecoveryCodeOnly = new(StringComparer.Ordinal)
    {
        ["POST api/speech/settings/cloud-consent"] = (null, NothingToAgree),
        ["DELETE api/speech/settings/cloud-consent"] = (null, NothingToAgree),
    };

    // Refused by the route's own session check, which answers without the restriction header.
    private static readonly string[] RefusedWithoutTheHeader =
    [
        "GET api/app-link/sign-in/apps",
        "POST api/app-link/sign-in/fresh/start",
        "GET api/app-link/sign-in/once/notices",
        "POST api/app-link/sign-in/once/notices/{id:guid}/seen",
    ];

    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-restricted-routes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(Path.Combine(_folder, UiHosting.IndexFile), "<html></html>");
    }

    [TearDown]
    public async Task TearDown()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<EmergencyLink>().ExecuteDeleteAsync();
        }

        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task A_recovery_code_session_is_refused_every_library_route_that_is_not_listed()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _folder);
        using var client = factory.CreateGuardedClient(allowAutoRedirect: false);
        await AuditusApiFactory.SignInAsync(client);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Database.ExecuteSqlRawAsync(RestrictSql)).ShouldBeGreaterThan(0);
        }

        await ShouldBeRefusedExceptAsync(factory, client, OpenToBoth.Concat(OpenToRecoveryCodeOnly).ToDictionary(StringComparer.Ordinal));
    }

    [Test]
    public async Task The_session_of_an_emergency_link_is_refused_every_library_route_that_is_not_listed()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _folder);
        (await factory.CreateSignedInClientAsync()).Dispose();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        using var client = factory.CreateGuardedClient(allowAutoRedirect: false);
        var value = RandomNumberGenerator.GetBytes(SignInProtocol.ValueBytes);
        await SeedLinkAsync(value);
        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value = Base64Url.EncodeToString(value) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldBeRefusedExceptAsync(factory, client, OpenToBoth);
    }

    [Test]
    public async Task The_refusals_without_the_header_do_not_meet_an_unrestricted_session()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _folder);
        using var client = factory.CreateGuardedClient(allowAutoRedirect: false);
        await AuditusApiFactory.SignInAsync(client);
        var routes = LibraryRoutes(factory).Where(route => RefusedWithoutTheHeader.Contains(route.Key)).ToList();

        routes.Count.ShouldBe(RefusedWithoutTheHeader.Length);
        foreach (var route in routes)
        {
            (await SendAsync(client, route)).Status.ShouldNotBe(HttpStatusCode.Forbidden, route.Key);
        }
    }

    [Test]
    public void A_server_installation_maps_no_further_library_route()
    {
        using var local = new AuditusApiFactory(uiRootPath: _folder);
        var expected = LibraryRoutes(local).Select(route => route.Key).ToList();

        foreach (var settings in new[] { LanSettings(), InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork) })
        {
            using var server = new AuditusApiFactory(uiRootPath: _folder, settings: settings);

            LibraryRoutes(server).Select(route => route.Key).Except(expected).ShouldBeEmpty();
        }
    }

    private static Dictionary<string, string?> LanSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = LanListener,
        [DeploymentDefaults.AllowedHostsKey] = LanAllowedHosts,
    };

    private static async Task ShouldBeRefusedExceptAsync(
        AuditusApiFactory factory, HttpClient client, IReadOnlyDictionary<string, (HttpStatusCode? Status, string Reason)> open)
    {
        (await client.GetAsync(SessionStillHoldsPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var answered = new Dictionary<string, HttpStatusCode>(StringComparer.Ordinal);
        var refusedWithoutHeader = new List<string>();
        var refused = 0;

        foreach (var route in LibraryRoutes(factory))
        {
            var (status, marked) = await SendAsync(client, route);
            if (status != HttpStatusCode.Forbidden)
            {
                answered.Add(route.Key, status);
                continue;
            }

            refused++;
            if (!marked)
            {
                refusedWithoutHeader.Add(route.Key);
            }
        }

        (await client.GetAsync(SessionStillHoldsPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        refused.ShouldBeGreaterThan(0);
        answered.Keys.Where(key => !open.ContainsKey(key)).Select(key => $"{key} -> {(int)answered[key]}").ShouldBeEmpty();
        open.Keys.Except(answered.Keys).ShouldBeEmpty();
        open.Where(entry => entry.Value.Status is { } status && answered[entry.Key] != status).Select(entry => entry.Key).ShouldBeEmpty();
        refusedWithoutHeader.ShouldBe(RefusedWithoutTheHeader, ignoreOrder: true);
    }

    private static async Task<(HttpStatusCode Status, bool Marked)> SendAsync(HttpClient client, (string Key, string Method, string Template) route)
    {
        using var request = new HttpRequestMessage(new HttpMethod(route.Method), PathOf(route.Template));
        if (!HttpMethods.IsGet(route.Method) && !HttpMethods.IsHead(route.Method))
        {
            request.Content = JsonContent.Create(new { });
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        return (response.StatusCode, response.Headers.Contains(UnrestrictedSessionRequirement.ResponseHeaderName));
    }

    private static List<(string Key, string Method, string Template)> LibraryRoutes(AuditusApiFactory factory)
    {
        var routes = new List<(string, string, string)>();
        foreach (var endpoint in factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            var assembly = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly
                ?? endpoint.Metadata.GetMetadata<System.Reflection.MethodInfo>()?.DeclaringType?.Assembly
                ?? endpoint.RequestDelegate!.Method.DeclaringType!.Assembly;
            if (assembly == typeof(Program).Assembly)
            {
                continue;
            }

            var template = endpoint.RoutePattern.RawText!.TrimStart('/');
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            routes.AddRange((methods is { Count: > 0 } ? methods : EveryMethod).Select(method => ($"{method} {template}", method, template)));
        }

        return routes;
    }

    private static string PathOf(string template) =>
        "/" + RouteParameter().Replace(template, match => match.Value.StartsWith("{*", StringComparison.Ordinal) ? CatchAllValue : RouteValue);

    private static async Task SeedLinkAsync(byte[] value)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new EmergencyLink
        {
            Id = Guid.NewGuid(), ValueHash = Convert.ToHexStringLower(SHA256.HashData(value)), CreatedUtc = now,
            ExpiresUtc = now + EmergencyLinkRules.LinkLifetime,
        });
        await context.SaveChangesAsync();
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
