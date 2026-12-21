// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Mcp;
using Microsoft.AspNetCore.HostFiltering;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Derives the library's hosting steps (host filter and Origin rule of its local mode) from what the installation already configures,
/// without a new setting. The native server (internet mode, every listener a unix socket behind Caddy) keeps both steps off and its own
/// rules alone, as before. The owner's computer (only loopback listeners and loopback names) gets the library's defaults: only this
/// computer's names, and writes only from its own origin. A local network installation (a listener beyond this computer, or a name in
/// <c>AllowedHosts</c> that is not loopback) gets LAN access with exactly the names of <c>AllowedHosts</c> (a same-port origin on one of
/// them is the own origin); a <c>*</c> or a name with a port there stops the start, because the filter can only accept names one by one.
/// The company server (internet mode, TCP behind its proxy network) gets its public host and its public origin, which may write with the
/// session cookie. Every setup but the native server accepts browser extensions without the session cookie (they write with their device
/// token, <c>credentials: 'omit'</c>), counts the session and passkey cookies as the app's own and leaves <c>/mcp</c> to Auditus' MCP rule;
/// in the Development environment the UI's development server may write with the session cookie as well.
/// </summary>
/// <param name="Setup">The kind of installation</param>
/// <param name="LanHosts">The host names beyond this computer the host filter accepts (local network or company server)</param>
/// <param name="PublicOrigin">The normalised public origin (internet mode); null otherwise</param>
/// <param name="IsDevelopment">True in the Development environment</param>
/// <param name="Problems">What stops the start; empty when the installation may start</param>
public sealed record AuditusHostingProfile(
    AuditusHostingSetup Setup,
    IReadOnlyList<string> LanHosts,
    string? PublicOrigin,
    bool IsDevelopment,
    IReadOnlyList<string> Problems)
{
    public const string DevelopmentUiOrigin = "http://localhost:4200";

    public const string StartRefusedPrefix = "Auditus does not start: ";

    public const string LanAllowedHostsProblem =
        "AllowedHosts must name every host name or address of the local network one by one (for example auditus.lan;192.168.1.20;localhost;127.0.0.1), without '*' and without a port, when Auditus listens beyond this computer: only these names are accepted.";

    public static readonly IReadOnlyList<string> ExtensionOrigins =
        [KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard];

    public static readonly IReadOnlyList<string> AppCookieNames = [SessionCookie.Name, PasskeyCookie.Name];

    /// <summary>Recognises the setup from the configuration and collects what stops its start.</summary>
    /// <param name="deployment">The section <c>Auditus:Deployment</c></param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    /// <param name="listeners">Where the API listens</param>
    /// <param name="isDevelopment">True in the Development environment</param>
    public static AuditusHostingProfile From(
        DeploymentOptions deployment, string? allowedHosts, DeploymentListeners listeners, bool isDevelopment)
    {
        if (deployment.IsInternet)
        {
            return Internet(deployment, listeners, isDevelopment);
        }

        var names = DeploymentListeners.Split(allowedHosts)
            .Where(name => !KcHostingDefaults.LoopbackHostNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var usable = names.Where(KcAllowedOrigins.IsValidHost).ToList();
        if (!ListensBeyondThisComputer(listeners) && usable.Count == 0)
        {
            return new(AuditusHostingSetup.LocalComputer, [], null, isDevelopment, []);
        }

        IReadOnlyList<string> problems = usable.Count == names.Count ? [] : [LanAllowedHostsProblem];
        return new(AuditusHostingSetup.LocalNetwork, usable, null, isDevelopment, problems);
    }

    /// <summary>True when a listener is not only this computer: a port setting, or a TCP URL whose host is not loopback.</summary>
    /// <param name="listeners">Where the API listens</param>
    public static bool ListensBeyondThisComputer(DeploymentListeners listeners) =>
        !string.IsNullOrWhiteSpace(listeners.HttpPorts)
        || !string.IsNullOrWhiteSpace(listeners.HttpsPorts)
        || DeploymentListeners.Split(listeners.Urls).Concat(listeners.KestrelEndpointUrls)
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Any(url => !DeploymentListeners.IsLoopbackUrl(url) && !DeploymentListeners.IsUnixSocketUrl(url));

    /// <summary>The origins that may write with the session cookie besides the own origin.</summary>
    public IReadOnlyList<string> CookieOrigins => Setup switch
    {
        AuditusHostingSetup.CompanyServer when PublicOrigin is not null => [PublicOrigin],
        AuditusHostingSetup.LocalComputer or AuditusHostingSetup.LocalNetwork when IsDevelopment => [DevelopmentUiOrigin],
        _ => [],
    };

    /// <summary>True on the company server: after the library's setup the host filter is narrowed back to exactly the public host.</summary>
    public bool NarrowsHostFilter => Setup == AuditusHostingSetup.CompanyServer && LanHosts.Count > 0;

    /// <summary>Allows exactly the public host (the library's local host list would add the loopback names); no request without a host.</summary>
    /// <param name="filtering">The resolved host filter options, in a <c>PostConfigure</c></param>
    public void NarrowHostFilter(HostFilteringOptions filtering)
    {
        filtering.AllowedHosts = [.. LanHosts];
        filtering.AllowEmptyHosts = false;
    }
    /// <summary>Sets the library's hosting options of this setup; the library always stays in its local mode.</summary>
    /// <param name="hosting">The library's hosting options, inside the <c>AddCogiArtCommon</c> callback</param>
    public void Apply(KcHostingOptions hosting)
    {
        hosting.Mode = KcHostingMode.Local;
        if (Setup == AuditusHostingSetup.NativeServer)
        {
            hosting.LocalHostFilteringEnabled = false;
            hosting.LocalOriginRuleEnabled = false;
            hosting.AllowLanAccess = true;
            return;
        }

        hosting.LocalHostFilteringEnabled = true;
        hosting.LocalOriginRuleEnabled = true;
        hosting.AllowLanAccess = Setup != AuditusHostingSetup.LocalComputer;
        hosting.LanHosts = LanHosts;
        hosting.AllowedOrigins = ExtensionOrigins;
        hosting.AllowedCookieOrigins = CookieOrigins;
        hosting.OriginRuleCookieNames = AppCookieNames;
        hosting.OriginRuleExemptPaths = [McpRoutes.Pattern];
    }

    private static AuditusHostingProfile Internet(DeploymentOptions deployment, DeploymentListeners listeners, bool isDevelopment)
    {
        if (InternetModeStartupCheck.TrustsUnixSocketProxy(deployment.TrustedProxyNetwork, listeners))
        {
            return new(AuditusHostingSetup.NativeServer, [], deployment.NormalizedPublicOrigin, isDevelopment, []);
        }

        var host = PublicOriginRule.HostOf(deployment.PublicOrigin);
        return new(AuditusHostingSetup.CompanyServer, host is null ? [] : [host], deployment.NormalizedPublicOrigin, isDevelopment, []);
    }
}
