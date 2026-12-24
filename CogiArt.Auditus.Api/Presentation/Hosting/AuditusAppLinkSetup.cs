// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Auditus as the source of the library's AppLink: linked CogiArt apps pull the AI providers, sealed and read-only. Auditus is never a
/// linked app. The address in the link code is decided by the installation alone (<see cref="EffectiveLinkBaseUrl"/>: the public origin
/// in the internet mode, the loopback address Auditus listens on otherwise), never by a request. The source is always on, because the
/// library refuses a model with the table of connected apps and the source off; an installation without such an address carries a
/// placeholder that never leaves it, since <see cref="AuditusSharedAiProviderReader"/> then allows no link code. Creating a code takes
/// a fresh, unrestricted sign-in.
/// </summary>
public static class AuditusAppLinkSetup
{
    private const string SecretPurpose = "CogiArt.Auditus.AppLink.v1";
    private const string SourceName = "Auditus";
    private const string NoAddressPlaceholder = "http://localhost/";

    /// <param name="options">The library's AppLink options</param>
    /// <param name="configuration">The host configuration (deployment section and listeners)</param>
    public static void Apply(KcAppLinkOptions options, IConfiguration configuration)
    {
        var deployment = configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions();
        deployment.ListeningUrls = DeploymentSetup.ReadListeners(configuration).Urls;
        options.SourceEnabled = true;
        options.SecretPurpose = SecretPurpose;
        options.SourceAddress = EffectiveLinkBaseUrl.Of(deployment) ?? NoAddressPlaceholder;
        options.SourceName = SourceName;
    }

    /// <param name="endpoints">The application's route builder</param>
    public static IEndpointRouteBuilder MapAuditusAppLink(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapCogiArtCommonAppLinkSource(
            CookieAuthenticationDefaults.AuthenticationScheme,
            KcAppLinkFreshSignIn.Policy(UnrestrictedSessionRequirement.PolicyName),
            Configure);
    }

    private static void Configure(RouteHandlerBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        if (kind == KcEndpointKind.SecretWrite)
        {
            endpoint.AddEndpointFilter<LinkCodeSessionRecheckFilter>();
        }
    }
}
