// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Options;

/// <summary>
/// The section <c>Auditus:VaultExtension</c>: the folder that holds the packed browser extensions of the channel vault, one zip per
/// browser family with a fixed name (<see cref="FileNameOf"/>), the files the owner downloads in the settings. <see cref="Folder"/> is
/// absolute or relative to the content root; the release build puts both zips into the default folder next to the API, a development
/// checkout has none. File names never come from a request.
/// </summary>
public sealed class VaultExtensionOptions
{
    public const string SectionName = "Auditus:VaultExtension";

    public const string DefaultFolder = "vault-extension";
    public const string ChromiumFileName = "auditus-channel-vault-chromium.zip";
    public const string FirefoxFileName = "auditus-channel-vault-firefox.zip";

    public string Folder { get; set; } = DefaultFolder;

    /// <param name="target">The browser family</param>
    /// <returns>The fixed file name of that family's zip</returns>
    public static string FileNameOf(VaultExtensionTarget target) => target switch
    {
        VaultExtensionTarget.Chromium => ChromiumFileName,
        VaultExtensionTarget.Firefox => FirefoxFileName,
        _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };
}
