// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Root's <c>--app-token</c> of the library (<see cref="KcAppTokenCommandLine"/>) with the rules of Auditus: a token is issued only where
/// programs on the same server are let in (<see cref="McpSameMachineAccess"/>), and never against an owner who switched external AI tools
/// off. While that switch was never touched, the yes behind the issue turns it on, before the secret is handed over, because the other app
/// calls Auditus at once. Root's yes stands in for the fresh sign-in a token of the owner needs. Everything else is the library's.
/// </summary>
public static class AuditusAppTokenCommandLine
{
    private const string ClosedMessage =
        "Programs on this server are not let in (Auditus:Mcp:AllowFromSameMachine, internet mode behind the unix socket); nothing was issued.";

    private const string SwitchedOffMessage =
        "The owner switched external AI tools off in the settings of Auditus; nothing was issued. Only the owner switches them on again.";

    /// <param name="services">The built host's services</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="output">Receives the secret, only when it is a pipe, or the state</param>
    /// <param name="error">Receives the outcome</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length < 2 || args[1] != KcAppTokenCommandLine.IssueVerb)
        {
            return await KcAppTokenCommandLine.RunAsync(services, args, output, error);
        }

        try
        {
            if (!services.GetRequiredService<McpSameMachineAccess>().IsOn)
            {
                await error.WriteLineAsync(ClosedMessage);
                return KcAppTokenCommandLine.FailedExitCode;
            }

            await using var scope = services.CreateAsyncScope();
            var switchedOn = await scope.ServiceProvider.GetRequiredService<AuditusDbContext>().McpSettings.AsNoTracking()
                .Where(setting => setting.Id == SingleRowIds.McpSetting)
                .Select(setting => (bool?)setting.Enabled)
                .FirstOrDefaultAsync();
            if (switchedOn == false)
            {
                await error.WriteLineAsync(SwitchedOffMessage);
                return KcAppTokenCommandLine.FailedExitCode;
            }

            await using var held = new StringWriter();
            var exitCode = await KcAppTokenCommandLine.RunAsync(services, args, held, error);
            if (exitCode == KcAppTokenCommandLine.SucceededExitCode
                && !await scope.ServiceProvider.GetRequiredService<IMcpSettingsRepository>()
                    .EnableIfNeverSetAsync(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime, CancellationToken.None))
            {
                // Switched off meanwhile: the secret is dropped here, so nobody holds it.
                await error.WriteLineAsync(SwitchedOffMessage);
                return KcAppTokenCommandLine.FailedExitCode;
            }

            await output.WriteAsync(held.ToString());
            await output.FlushAsync();
            return exitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}).");
            return KcAppTokenCommandLine.FailedExitCode;
        }
    }
}
