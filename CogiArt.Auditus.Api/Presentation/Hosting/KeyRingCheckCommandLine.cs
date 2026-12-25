// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The key ring check of a release before it takes over a server: <c>CogiArt.Auditus.Api --check-key-ring</c>, run with the service's
/// user and environment (<c>deploy/install-release.sh</c>), answers <c>yes</c> (exit 0) when the start of this program accepts the key
/// ring and it holds keys, <c>empty</c> (exit 2) when the rules are met but the key ring folder is missing or holds no key, otherwise
/// <c>no</c> (exit 1). It prints nothing else: no path, no key, no certificate. In the internet mode it applies Auditus' own key ring
/// rules and those of the library's server mode: an absolute folder, a usable certificate, no unprotected key file and, when the folder
/// holds keys, a protect and unprotect round trip plus the decryption of every unexpired key. When every key has expired, there is no
/// round trip (it would need a new key, which only a start writes); a ring whose expired keys cannot be read is <c>no</c>. It never
/// writes a key, opens no database and listens on no port. In the local mode the library has no such check, so the answer is
/// <c>yes</c> once the key ring could be set up.
/// </summary>
public static class KeyRingCheckCommandLine
{
    public const string CheckSwitch = "--check-key-ring";
    public const string Yes = "yes";
    public const string No = "no";
    public const string Empty = "empty";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int EmptyExitCode = 2;

    private const string KeyFilePattern = "key-*.xml";

    /// <summary>True only when the first argument is exactly <see cref="CheckSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], CheckSwitch, StringComparison.Ordinal);

    /// <param name="args">The command line arguments: the switch, then configuration arguments</param>
    /// <param name="output">Receives the answer, one line</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output)
    {
        var answer = await AnswerAsync(args.Skip(1).ToArray());
        await output.WriteLineAsync(answer);
        return answer switch
        {
            Yes => SucceededExitCode,
            Empty => EmptyExitCode,
            _ => FailedExitCode,
        };
    }

    private static async Task<string> AnswerAsync(string[] configurationArguments)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = configurationArguments });
            builder.Configuration.AddAuditusSecretFiles();
            builder.Logging.ClearProviders();
            builder.Services.AddAuditusDataProtection(builder.Configuration);
            builder.Services.Configure<KeyManagementOptions>(keys => keys.AutoGenerateKeys = false);
            await using var app = builder.Build();
            var deployment = builder.Configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions();
            return deployment.IsInternet ? AnswerOnServer(app.Services, builder.Configuration[DataProtectionSetup.KeyRingPathKey]) : Yes;
        }
        catch (Exception)
        {
            return No;
        }
    }

    private static string AnswerOnServer(IServiceProvider services, string? keyRingPath)
    {
        var keys = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
        var hosting = new KcHostingOptions { Mode = KcHostingMode.Server, KeyRingPath = keyRingPath };
        if (KcKeyRingCheck.FindProblems(hosting, keys, OperatingSystem.IsWindows()).Count > 0)
        {
            return No;
        }

        if (!Directory.Exists(keyRingPath) || !Directory.EnumerateFiles(keyRingPath, KeyFilePattern).Any())
        {
            return Empty;
        }

        return KcKeyRingCheck.RoundTripProblems(services, TimeProvider.System.GetUtcNow()).Count == 0 ? Yes : No;
    }
}
