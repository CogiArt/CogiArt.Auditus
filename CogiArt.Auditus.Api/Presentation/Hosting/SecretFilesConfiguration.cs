// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Configuration.KeyPerFile;
using Microsoft.Extensions.FileProviders;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Reads secrets from a folder with one file per setting (the file name is the setting with "__" between its parts, for example
/// <c>ConnectionStrings__Default</c>), as a container gets them from a read-only mount. Off unless the environment variable
/// <see cref="DirectoryVariable"/> names a folder; a named folder that does not exist stops the start. Added last, so a file wins
/// over the environment. Line breaks at the end of a value are removed (a file written with <c>echo</c> ends with one); other
/// whitespace is kept. Values are never logged.
/// </summary>
public static class SecretFilesConfiguration
{
    public const string DirectoryVariable = "AUDITUS_SECRETS_DIRECTORY";

    private const string MissingFolderMessage = DirectoryVariable + " names a folder that does not exist.";

    /// <param name="configuration">The configuration being built</param>
    /// <param name="directory">The folder; when null or blank, nothing is added</param>
    public static IConfigurationBuilder AddAuditusSecretFiles(this IConfigurationBuilder configuration, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return configuration;
        }

        if (!Directory.Exists(directory))
        {
            throw new InvalidOperationException(MissingFolderMessage);
        }

        var files = new KeyPerFileConfigurationSource
        {
            FileProvider = new PhysicalFileProvider(Path.GetFullPath(directory)),
            Optional = false,
            ReloadOnChange = false,
        };
        return configuration.Add(new TrimmedKeyPerFileConfigurationSource(files));
    }

    /// <summary>Adds the folder named by <see cref="DirectoryVariable"/>, if any.</summary>
    /// <param name="configuration">The configuration being built</param>
    public static IConfigurationBuilder AddAuditusSecretFiles(this IConfigurationBuilder configuration) =>
        configuration.AddAuditusSecretFiles(Environment.GetEnvironmentVariable(DirectoryVariable));
}
