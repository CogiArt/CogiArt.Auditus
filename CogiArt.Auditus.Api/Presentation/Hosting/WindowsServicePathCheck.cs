// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Infrastructure.Security;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Refuses the start of a Windows service with a relative folder setting. The service control manager starts a service in
/// <c>C:\Windows\System32</c>, and the key ring, its certificate, the helpers' stores, the setup code file and the secrets folder are
/// resolved against that working folder, so a relative value would put the installation's keys into the system folder. Outside a
/// Windows service (console, systemd, tests) relative values keep working. The message names the settings, never their values.
/// </summary>
public static class WindowsServicePathCheck
{
    public const string SecretsDirectoryVariable = SecretFilesConfiguration.DirectoryVariable;

    public static readonly IReadOnlyList<string> PathKeys =
    [
        DataProtectionSetup.KeyRingPathKey,
        DataProtectionSetup.CertificatePathKey,
        LinkedDeviceHelperOptions.SectionName + ConfigurationPath.KeyDelimiter + nameof(LinkedDeviceHelperOptions.DataPath),
        DeploymentOptions.SectionName + ConfigurationPath.KeyDelimiter + nameof(DeploymentOptions.SetupCodePath),
    ];

    private const string StartRefusedPrefix =
        "A Windows service needs absolute folders (its working folder is the system folder); these settings are relative: ";

    private const string NameSeparator = ", ";

    /// <summary>The settings (and the secrets folder variable) whose value is set but not an absolute path.</summary>
    /// <param name="configuration">The application configuration</param>
    /// <param name="secretsDirectory">The value of <see cref="SecretFilesConfiguration.DirectoryVariable"/>, if any</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    public static IReadOnlyList<string> FindRelativePaths(IConfiguration configuration, string? secretsDirectory, bool isWindowsService)
    {
        if (!isWindowsService)
        {
            return [];
        }

        var problems = PathKeys.Where(key => IsRelative(configuration[key])).ToList();
        if (IsRelative(secretsDirectory))
        {
            problems.Add(SecretsDirectoryVariable);
        }

        return problems;
    }

    /// <summary>Throws when <see cref="FindRelativePaths"/> names a setting.</summary>
    /// <param name="configuration">The application configuration</param>
    /// <param name="secretsDirectory">The value of <see cref="SecretFilesConfiguration.DirectoryVariable"/>, if any</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    public static void ThrowIfRelative(IConfiguration configuration, string? secretsDirectory, bool isWindowsService)
    {
        var problems = FindRelativePaths(configuration, secretsDirectory, isWindowsService);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(StartRefusedPrefix + string.Join(NameSeparator, problems));
        }
    }

    private static bool IsRelative(string? value) => !string.IsNullOrWhiteSpace(value) && !Path.IsPathFullyQualified(value);
}
