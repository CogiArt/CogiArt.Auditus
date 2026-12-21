// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Options;

/// <summary>
/// The section <c>Auditus:Deployment</c>: how this installation is reached. <see cref="DeploymentMode.Local"/> (the default) is the
/// owner's own computer on 127.0.0.1, unchanged; <see cref="DeploymentMode.Internet"/> is a server behind a reverse proxy, which
/// starts only when <c>InternetModeStartupCheck</c> finds every setting in order. <see cref="RequireSetupCode"/> asks for the one-time
/// setup code in the local mode too (set only by the Windows installation).
/// </summary>
public sealed class DeploymentOptions
{
    public const string SectionName = "Auditus:Deployment";

    /// <summary>Local (default) or Internet.</summary>
    public DeploymentMode Mode { get; set; } = DeploymentMode.Local;

    /// <summary>The public address of the installation, scheme and host only (for example <c>https://auditus.example.ch</c>).</summary>
    public string? PublicOrigin { get; set; }

    /// <summary>The binding URLs the API listens on (<c>urls</c>), filled in at the start from the host configuration; not a setting.</summary>
    public string? ListeningUrls { get; set; }

    /// <summary>The network of the reverse proxy in CIDR form; forwarded headers are trusted from this network only.</summary>
    public string? TrustedProxyNetwork { get; set; }

    /// <summary>Where the one-time setup code is written; by default <c>setup-code.txt</c> in the data folder next to the key ring.</summary>
    public string? SetupCodePath { get; set; }

    /// <summary>
    /// True when the first setup in the local mode needs the one-time setup code as well (default false). Only the Windows installation
    /// sets it: 127.0.0.1 answers every user of the PC, so the code keeps other users of the same PC from taking over a fresh Auditus.
    /// The internet mode always needs the code.
    /// </summary>
    public bool RequireSetupCode { get; set; }

    public bool IsInternet => Mode == DeploymentMode.Internet;

    /// <summary>Where the setup code comes from, or null when the first setup needs none (the local mode without <see cref="RequireSetupCode"/>).</summary>
    public SetupCodeSource? SetupCodeOrigin => IsInternet
        ? SetupCodeSource.Server
        : RequireSetupCode ? SetupCodeSource.StartMenu : null;

    /// <summary>The public origin in its normalised form (<c>https://host</c> or <c>https://host:port</c>, lower case); null when invalid.</summary>
    public string? NormalizedPublicOrigin => PublicOriginRule.Normalize(PublicOrigin);

    /// <summary>The first address on this computer that Auditus listens on (for example <c>http://127.0.0.1:5080</c>); null when there is none.</summary>
    public string? ListeningAddress => DeploymentListeners.FirstLoopbackAddress(ListeningUrls);

    /// <summary>The configured code file, or <c>setup-code.txt</c> in the folder that holds the key ring folder.</summary>
    /// <param name="keyRingPath">The resolved key ring folder</param>
    public string ResolveSetupCodePath(string keyRingPath) =>
        !string.IsNullOrWhiteSpace(SetupCodePath)
            ? SetupCodePath
            : Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(keyRingPath))!, SetupCodeRules.FileName);
}
