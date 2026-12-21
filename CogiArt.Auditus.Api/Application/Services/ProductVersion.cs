// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The product version of the running build: the informational version of the API assembly without its build metadata (the part
/// after <c>+</c>, for example the commit the SDK appends). A release build sets it with <c>dotnet publish -p:Version=X.Y.Z</c>
/// (<c>deploy/windows/build-windows-bundle.ps1</c>); an unstamped build carries the default <c>0.0.0-dev</c> of the project file, so it
/// is never mistaken for a release. <c>GET /api/version</c>, the MCP server info and the app version told to Telegram all read
/// <see cref="Current"/>.
/// </summary>
public static class ProductVersion
{
    public const string Unknown = "0.0.0";

    private const char BuildMetadataSeparator = '+';

    public static string Current { get; } =
        Of(typeof(ProductVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public static string Of(string? informationalVersion)
    {
        var version = informationalVersion?.Split(BuildMetadataSeparator)[0].Trim();
        return string.IsNullOrEmpty(version) ? Unknown : version;
    }
}
