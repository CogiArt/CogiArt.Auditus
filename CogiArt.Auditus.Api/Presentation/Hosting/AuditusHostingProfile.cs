// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Mcp;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Derives the library's hosting options from what the installation already configures, without a new setting. An installation in the
/// internet mode (the native server on unix sockets and the company server behind its proxy network) runs the library's server mode with
/// the public origin, the key ring folder, the proxy network (company server only; on the native server the unix socket is the trusted
/// proxy) and Auditus' own Content-Security-Policy and Permissions-Policy (the page uses the microphone). The owner's computer (only
/// loopback listeners and loopback names) gets the library's local mode with its defaults: only this computer's names, and writes only
/// from its own origin. A local network installation (a listener beyond this computer, or a name in <c>AllowedHosts</c> that is not
/// loopback) gets LAN access with exactly the names of <c>AllowedHosts</c> (a same-port origin on one of them is the own origin); a
/// <c>*</c> or a name with a port there stops the start, because the filter can only accept names one by one. Every setup accepts browser
/// extensions without the session cookie (they write with their device token, <c>credentials: 'omit'</c>), counts the session and passkey
/// cookies as the app's own and leaves <c>/mcp</c> to Auditus' MCP rule; in the Development environment the UI's development server may
/// write with the session cookie as well (local mode only). In every setup <see cref="FrameOriginsKey"/> names the origins of a page
/// that shows Auditus together with other apps; none by default.
/// </summary>
/// <param name="Setup">The kind of installation</param>
/// <param name="LanHosts">The host names beyond this computer the host filter accepts (local network)</param>
/// <param name="PublicOrigin">The normalised public origin (internet mode); null otherwise</param>
/// <param name="IsDevelopment">True in the Development environment</param>
/// <param name="Problems">What stops the start; empty when the installation may start</param>
/// <param name="KeyRingPath">The configured key ring folder (server setups)</param>
/// <param name="TrustedProxyNetwork">The network of the reverse proxy (company server); null when the unix socket is the proxy</param>
public sealed record AuditusHostingProfile(
    AuditusHostingSetup Setup,
    IReadOnlyList<string> LanHosts,
    string? PublicOrigin,
    bool IsDevelopment,
    IReadOnlyList<string> Problems,
    string? KeyRingPath = null,
    string? TrustedProxyNetwork = null)
{
    public const string DevelopmentUiOrigin = "http://localhost:4200";

    public const string FrameOriginsKey = "Auditus:Hosting:FrameOrigins";

    public const string StartRefusedPrefix = "Auditus does not start: ";

    public const string LanAllowedHostsProblem =
        "AllowedHosts must name every host name or address of the local network one by one (for example auditus.lan;192.168.1.20;localhost;127.0.0.1), without '*' and without a port, when Auditus listens beyond this computer: only these names are accepted.";

    public static readonly IReadOnlyList<string> ExtensionOrigins =
        [KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard];

    public static readonly IReadOnlyList<string> AppCookieNames = [SessionCookie.Name, PasskeyCookie.Name];

    /// <param name="configuration">The host configuration</param>
    /// <returns>The entries of <see cref="FrameOriginsKey"/>; the library checks their form before the start</returns>
    public static IReadOnlyList<string> FrameOriginsOf(IConfiguration configuration) =>
        configuration.GetSection(FrameOriginsKey).GetChildren()
            .Select(child => child.Value?.Trim())
            .Where(value => !string.IsNullOrEmpty(value))
            .Select(value => value!)
            .ToList();

    /// <summary>Recognises the setup from the configuration and collects what stops its start.</summary>
    /// <param name="deployment">The section <c>Auditus:Deployment</c></param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    /// <param name="listeners">Where the API listens</param>
    /// <param name="isDevelopment">True in the Development environment</param>
    /// <param name="keyRingPath">The configured key ring folder, <c>Security:KeyRingPath</c></param>
    public static AuditusHostingProfile From(
        DeploymentOptions deployment, string? allowedHosts, DeploymentListeners listeners, bool isDevelopment, string? keyRingPath = null)
    {
        if (deployment.IsInternet)
        {
            return Internet(deployment, listeners, isDevelopment, keyRingPath);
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

    /// <summary>True for the setups that run the library's server mode.</summary>
    public bool IsServer => Setup is AuditusHostingSetup.NativeServer or AuditusHostingSetup.CompanyServer;

    /// <summary>
    /// The origins that may write with the session cookie besides the own origin (local mode). On a server the library accepts the public
    /// origin by itself.
    /// </summary>
    public IReadOnlyList<string> CookieOrigins => !IsServer && IsDevelopment ? [DevelopmentUiOrigin] : [];

    /// <summary>Sets the library's hosting options of this setup.</summary>
    /// <param name="hosting">The library's hosting options, inside the <c>AddCogiArtCommon</c> callback</param>
    public void Apply(KcHostingOptions hosting)
    {
        hosting.AllowedOrigins = ExtensionOrigins;
        hosting.OriginRuleCookieNames = AppCookieNames;
        hosting.OriginRuleExemptPaths = [McpRoutes.Pattern];
        if (IsServer)
        {
            ApplyServer(hosting);
            return;
        }

        hosting.Mode = KcHostingMode.Local;
        hosting.LocalHostFilteringEnabled = true;
        hosting.LocalOriginRuleEnabled = true;
        hosting.AllowLanAccess = Setup == AuditusHostingSetup.LocalNetwork;
        hosting.LanHosts = LanHosts;
        hosting.AllowedCookieOrigins = CookieOrigins;
    }

    private void ApplyServer(KcHostingOptions hosting)
    {
        hosting.Mode = KcHostingMode.Server;
        hosting.PublicOrigin = PublicOrigin;
        hosting.KeyRingPath = KeyRingPath;
        hosting.TrustedProxyNetwork = TrustedProxyNetwork;
        hosting.ContentSecurityPolicy = SecurityHeaderValues.ContentSecurityPolicy;
        hosting.PermissionsPolicy = SecurityHeaderValues.PermissionsPolicy;
    }

    private static AuditusHostingProfile Internet(
        DeploymentOptions deployment, DeploymentListeners listeners, bool isDevelopment, string? keyRingPath)
    {
        var socketProxy = InternetModeStartupCheck.TrustsUnixSocketProxy(deployment.TrustedProxyNetwork, listeners);
        return new(
            socketProxy ? AuditusHostingSetup.NativeServer : AuditusHostingSetup.CompanyServer,
            [],
            deployment.NormalizedPublicOrigin,
            isDevelopment,
            [],
            keyRingPath,
            socketProxy ? null : deployment.TrustedProxyNetwork);
    }
}
