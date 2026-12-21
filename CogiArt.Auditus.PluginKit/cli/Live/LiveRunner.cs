// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Network;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.PluginKit.Cli.Packaging;
using CogiArt.Auditus.PluginKit.Cli.Replay;

namespace CogiArt.Auditus.PluginKit.Cli.Live;

/// <summary>
/// Runs the real script against the real channel through the server's runner and its guarded client (HTTPS only, no redirect, no
/// cookies, no proxy, private addresses refused). Nothing is stored. <c>read</c> and <c>readOne</c> first run <c>check</c> to learn
/// the account, unless the account is given. Secrets are only used by the host; they are never printed.
/// </summary>
public static class LiveRunner
{
    private const int ShownTextChars = 300;
    private const string Ellipsis = "...";
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <param name="loaded">The package</param>
    /// <param name="options">What the person asked for</param>
    /// <param name="secrets">The secret values</param>
    /// <param name="console">Where the report goes</param>
    /// <param name="cancellationToken">Cancels the run</param>
    public static async Task<int> RunAsync(
        LoadedPackage loaded, LiveOptions options, PluginSecretValues secrets, CliConsole console, CancellationToken cancellationToken)
    {
        var counter = new CountingHandler(NetworkHttpClientSetup.CreatePrimaryHandler(new DnsHostAddressResolver()));
        using var clients = new StandalonePluginHttpClientFactory(counter);
        var log = new RunLog();
        var runner = new ChannelPluginRunner(
            clients, TimeProvider.System, log, ChannelPluginRunOptions.Default with { NoteSink = code => console.Out.WriteLine("note: " + code) });
        var input = new PluginRunInput(loaded.Package, options.Settings, secrets, null);
        var exitCode = await RunModeAsync(runner, input, options, console, cancellationToken);
        console.Out.WriteLine($"network calls: {counter.Count}");
        if (exitCode != ExitCodes.Ok)
        {
            foreach (var line in log.Lines)
            {
                console.Out.WriteLine("Host log: " + line);
            }
        }

        return exitCode;
    }

    private static async Task<int> RunModeAsync(
        ChannelPluginRunner runner, PluginRunInput input, LiveOptions options, CliConsole console, CancellationToken cancellationToken)
    {
        PluginAccountIdentity account;
        if (options.AccountId is { } id)
        {
            account = new PluginAccountIdentity(id, options.AccountName ?? id);
        }
        else
        {
            var check = await runner.CheckAsync(input, cancellationToken);
            if (check.Outcome != PluginRunOutcome.Ok)
            {
                console.Out.WriteLine("check: " + Describe(check.Outcome, check.RetryAfterSeconds));
                return ExitCodes.LiveFailed;
            }

            account = check.Account!;
            console.Out.WriteLine($"check: accepted, user id {account.UserId}, user name {account.UserName}");
            if (options.Mode == LiveMode.Check)
            {
                return ExitCodes.Ok;
            }
        }

        input = input with { Account = account };
        return options.Mode == LiveMode.ReadOne
            ? await ReadOneAsync(runner, input, options, console, cancellationToken)
            : await ReadAsync(runner, input, options, console, cancellationToken);
    }

    private static async Task<int> ReadAsync(
        ChannelPluginRunner runner, PluginRunInput input, LiveOptions options, CliConsole console, CancellationToken cancellationToken)
    {
        var result = await runner.ReadAsync(input, options.State, options.SinceUtc, options.MaxMessages, cancellationToken);
        if (result.Outcome != PluginRunOutcome.Ok)
        {
            console.Out.WriteLine("read: " + Describe(result.Outcome, result.RetryAfterSeconds));
            return ExitCodes.LiveFailed;
        }

        console.Out.WriteLine(
            $"read: ok, {result.Messages.Count} message(s), {result.Dropped} dropped by the host, complete: {(result.Complete ? "yes" : "no")}, "
            + $"state: {(result.State is null ? "none" : result.State.Length + " characters")}");
        if (result.State is { } state)
        {
            console.Out.WriteLine("state: " + state);
        }

        for (var index = 0; index < result.Messages.Count; index++)
        {
            Write(console.Out, index + 1, result.Messages[index]);
        }

        return ExitCodes.Ok;
    }

    private static async Task<int> ReadOneAsync(
        ChannelPluginRunner runner, PluginRunInput input, LiveOptions options, CliConsole console, CancellationToken cancellationToken)
    {
        var result = await runner.ReadOneAsync(input, options.Id!, options.Conversation, cancellationToken);
        if (result.Outcome != PluginRunOutcome.Ok)
        {
            console.Out.WriteLine("readOne: " + Describe(result.Outcome, result.RetryAfterSeconds));
            return ExitCodes.LiveFailed;
        }

        if (result.Message is null)
        {
            console.Out.WriteLine("readOne: ok, the message is gone or no longer addressed to the owner.");
        }
        else
        {
            console.Out.WriteLine("readOne: ok");
            Write(console.Out, 1, result.Message);
        }

        return ExitCodes.Ok;
    }

    private static void Write(TextWriter output, int number, PluginMessage message)
    {
        var notification = message.Notification;
        output.WriteLine(
            $"{number}. {notification.Kind} {notification.CreatedUtc.ToString(TimeFormat, CultureInfo.InvariantCulture)} "
            + $"from {notification.SenderName} <{notification.SenderAddress}> id {message.Id}"
            + (message.Conversation is null ? string.Empty : $" conversation {message.Conversation}")
            + (notification.IsFromBot ? " (bot)" : string.Empty));
        output.WriteLine("   " + Cut(notification.Text).Replace("\n", "\n   "));
    }

    private static string Cut(string text) => text.Length > ShownTextChars ? text[..ShownTextChars] + Ellipsis : text;

    private static string Describe(PluginRunOutcome outcome, int? retryAfterSeconds) => outcome switch
    {
        PluginRunOutcome.Ok => "ok",
        PluginRunOutcome.SignInRequired => "the channel did not accept the credential or the user (sign-in required).",
        PluginRunOutcome.RateLimited => "the channel says: too many requests" + (retryAfterSeconds is { } seconds ? $", retry after {seconds} s." : "."),
        PluginRunOutcome.Unavailable => "the channel could not be reached, answered with an error, a redirect or too much data.",
        PluginRunOutcome.TimeLimit => "the run took too long (script time or the 120 seconds for the whole run).",
        _ => "the plugin failed: it threw, returned something malformed, or broke a rule of the host (undeclared route, a bad value, the 21st call).",
    };
}
