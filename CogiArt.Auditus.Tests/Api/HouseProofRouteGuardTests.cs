// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every route that asks for a fresh sign-in, or that the library marks as needing the owner's proof at the other app, either takes the
/// proof step of Auditus or stands on a list with the reason why it does not. A new route is found by itself. An exempt prefix also
/// covers routes added under it later.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HouseProofRouteGuardTests
{
    private static readonly string[] StepRoutes =
    [
        "POST api/llm/providers",
        "POST api/mcp/tokens",
        "PUT api/llm/providers/{providerId}",
        "PUT api/speech/settings",
        "POST api/speech/settings/cloud-consent",
        "PUT api/llm/shared/choice",
        "POST api/source-accounts",
        "PUT api/source-accounts/{id:guid}/password",
        "PUT api/source-accounts/{id:guid}/connection",
        "PUT api/source-accounts/{id:guid}/processing-mode",
        "POST api/mastodon-accounts",
        "PUT api/mastodon-accounts/{id:guid}/token",
        "POST api/slack-accounts",
        "PUT api/slack-accounts/{id:guid}/token",
        "POST api/plugin-accounts",
        "PUT api/plugin-accounts/{id:guid}/secret",
        "POST api/telegram-sign-ins",
        "POST api/telegram-sign-ins/accounts/{accountId:guid}",
        "POST api/microsoft-sign-ins",
        "POST api/microsoft-sign-ins/accounts/{accountId:guid}",
        "POST api/microsoft-sign-ins/accounts/{accountId:guid}/open-links",
        "POST api/discourse-accounts/authorisations",
        "POST api/discourse-accounts/{accountId:guid}/authorisations",
        "POST api/misskey-accounts/authorisations",
        "POST api/misskey-accounts/{accountId:guid}/authorisations",
        "POST api/linked-device-links",
        "POST api/linked-device-links/accounts/{accountId:guid}",
        "POST api/llm/models",
        "PUT api/llm/models/{modelId}/enabled",
    ];

    private static readonly Dictionary<string, string> ExemptRoutes = new(StringComparer.Ordinal)
    {
        ["DELETE api/llm/providers/{providerId}"] = "removing stays free",
        ["DELETE api/source-accounts/{id:guid}"] = "removing stays free",
        ["DELETE api/llm/shared/choice"] = "removing stays free: goes back to the providers the installation holds already",
        ["POST api/speech/models/install"] = "loads offered models into the local speech service; choosing such a model takes no step either",
        ["PUT api/llm/models/{modelId}/default"] = "chooses among providers that are switched on already",
    };

    private static readonly Dictionary<string, string> ExemptPrefixes = new(StringComparer.Ordinal)
    {
        ["api/session/"] = "the owner's own ways in: a derived session changes no own credential",
        ["api/vault"] = "the browser extension, inbound",
        ["api/channel-plugins"] = "plugins of the installation, not one of the steps",
        ["api/private-destinations"] = "destinations in the own network",
        ["api/owner-notifications"] = "messages to the owner",
        ["api/microsoft-sign-in/"] = "the app registration of a mail account",
        ["api/mcp-access"] = "inbound access",
        ["api/mcp/"] = "revoking and reading; creating a token takes the step",
        ["api/app-link/"] = "apps that pull from this one",
    };

    private AuditusApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new AuditusApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public void Every_route_that_asks_for_a_proof_takes_the_step_or_says_why_not()
    {
        var offenders = Routes()
            .Where(route => AsksForProof(route.Endpoint) && !TakesStep(route.Endpoint))
            .Where(route => !ExemptRoutes.ContainsKey(route.Name)
                && !ExemptPrefixes.Keys.Any(prefix => route.Path.StartsWith(prefix, StringComparison.Ordinal)))
            .Select(route => route.Name)
            .ToList();

        offenders.ShouldBeEmpty(
            "These routes ask for a fresh proof and take no step for a session of the other app. Add [HouseProof] (or the step of the "
            + "speech endpoints), or list the route here with the reason.");
    }

    [Test]
    public void The_step_is_taken_by_exactly_the_routes_that_connect_or_send_something_new() =>
        Routes().Where(route => TakesStep(route.Endpoint)).Select(route => route.Name)
            .ShouldBe(StepRoutes, ignoreOrder: true);

    [Test]
    public void The_list_of_exempt_routes_names_no_route_that_is_gone() =>
        ExemptRoutes.Keys.Except(Routes().Select(route => route.Name)).ShouldBeEmpty();

    private IEnumerable<(string Name, string Path, RouteEndpoint Endpoint)> Routes() =>
        _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method =>
                {
                    var path = endpoint.RoutePattern.RawText!.TrimStart('/');
                    return ($"{method} {path}", path, endpoint);
                }));

    private static bool TakesStep(Endpoint endpoint) => endpoint.Metadata.GetMetadata<IHouseProofStep>() is not null;

    private static bool AsksForProof(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<KcProvenAtHouseMetadata>() is not null
        || endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data =>
            data.Policy is FreshSignInRequirement.PolicyName or FreshSignInRequirement.PasskeyPolicyName
                or UnrestrictedSessionRequirement.PolicyName);
}
