// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Auditus as the source of the library's AppLink: linked CogiArt apps pull the AI providers, sealed and read-only. The library's linked
/// side stays off, so it takes over no settings of another app; what Auditus reads over that link it reads itself (the AI providers on
/// the owner's choice, and the voice, see <see cref="Infrastructure.Security.HouseVoice"/>). It can take the owner's sign-in from one and keeps its own sessions
/// (<see cref="AuditusSignInAppSessions"/>). That switch is on in every installation, because the library's tables and the switch belong
/// together; an installation in a local network has no route for it (<see cref="MapAuditusSharedSignIn"/>). The address in the link code is decided by the installation alone (<see cref="EffectiveLinkBaseUrl"/>: the public origin
/// in the internet mode, the loopback address Auditus listens on otherwise), never by a request. The source is always on, because the
/// library refuses a model with the table of connected apps and the source off; an installation without such an address carries a
/// placeholder that never leaves it, since <see cref="AuditusSharedAiProviderReader"/> then allows no link code. Creating a code takes
/// a fresh, unrestricted sign-in.
/// </summary>
public static class AuditusAppLinkSetup
{
    private const string SecretPurpose = "CogiArt.Auditus.AppLink.v1";
    private const string SourceName = "Auditus";
    private const string AppName = "auditus";
    private const string NoAddressPlaceholder = "http://localhost/";
    private const string AllowedHostsKey = "AllowedHosts";

    /// <param name="options">The library's AppLink options</param>
    /// <param name="configuration">The host configuration (deployment section and listeners)</param>
    public static void Apply(KcAppLinkOptions options, IConfiguration configuration)
    {
        var deployment = configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions();
        deployment.ListeningUrls = DeploymentSetup.ReadListeners(configuration).Urls;
        options.SourceEnabled = true;
        options.SignInOnlyEnabled = true;
        options.SecretPurpose = SecretPurpose;
        options.SourceAddress = EffectiveLinkBaseUrl.Of(deployment) ?? NoAddressPlaceholder;
        options.SourceName = SourceName;
        // The house offers a pairing code for one app name and takes it only under that name.
        options.AppName = AppName;
        // In the internet mode the library takes the public origin of the server itself.
        options.ReturnOrigin = CanonicalLocalAddress.Of(deployment, AllowedHosts(configuration));
    }

    private static string[] AllowedHosts(IConfiguration configuration)
    {
        var names = DeploymentListeners.Split(configuration[AllowedHostsKey]).ToArray();
        return names.Length == 0 ? [DeploymentDefaults.AnyHost] : names;
    }

    // This list is for unrestricted sessions; Auditus applies its own session rule to the route.
    private static void CloseListOfAppsToRestrictedSessions(EndpointBuilder builder)
    {
        if (builder is RouteEndpointBuilder route
            && string.Equals(route.RoutePattern.RawText?.TrimStart('/'), AppLinkRoutes.ClientApps, StringComparison.Ordinal))
        {
            builder.Metadata.Add(new AuthorizeAttribute(UnrestrictedSessionRequirement.SessionPolicyName));
        }
    }

    /// <param name="endpoints">The application's route builder</param>
    public static IEndpointRouteBuilder MapAuditusAppLink(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapCogiArtCommonAppLinkSource(
            CookieAuthenticationDefaults.AuthenticationScheme,
            KcAppLinkFreshSignIn.Policy(UnrestrictedSessionRequirement.PolicyName),
            Configure);
    }

    /// <summary>Maps the routes of the shared sign-in, except in a local network: there the pages are served over plain http, so no
    /// sign-in of another app may pass.</summary>
    /// <param name="endpoints">The application's route builder</param>
    public static IEndpointRouteBuilder MapAuditusSharedSignIn(this IEndpointRouteBuilder endpoints)
    {
        var hosting = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting;
        return hosting.AllowLanAccess ? endpoints : endpoints.MapCogiArtCommonSignInOnly((endpoint, kind) =>
        {
            KcEndpointKindPolicies.Apply(endpoint, kind);
            endpoint.AddEndpointFilter<SignInStartAfterHandOverFilter>();
        });
    }

    private static void Configure(RouteHandlerBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        endpoint.Add(CloseListOfAppsToRestrictedSessions);
        if (kind == KcEndpointKind.SecretWrite)
        {
            endpoint.AddEndpointFilter<LinkCodeSessionRecheckFilter>();
        }
    }
}
