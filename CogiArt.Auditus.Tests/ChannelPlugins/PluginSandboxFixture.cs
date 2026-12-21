// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Microsoft.Extensions.Logging.Abstractions;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// Builds a runner around a replay transport with short limits, and run inputs for a script of the test.
/// </summary>
internal static class PluginSandboxFixture
{
    internal const string Secret = "secret-token-marker-0123456789";

    internal static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    internal static readonly ChannelPluginRunOptions FastOptions = ChannelPluginRunOptions.Default with
    {
        ScriptTime = TimeSpan.FromMilliseconds(500),
        WallTime = TimeSpan.FromSeconds(20),
        MemoryBytes = 32L * 1024 * 1024,
    };

    internal static ChannelPluginRunner Runner(StandalonePluginHttpClientFactory clients, ChannelPluginRunOptions? options = null) =>
        new(clients, new FixedTimeProvider(Now), NullLogger<ChannelPluginRunner>.Instance, options ?? FastOptions);

    internal static PluginRunInput Input(string script, string manifest = PluginZip.Manifest)
    {
        var entries = PluginZip.ValidEntries();
        entries["plugin.js"] = Encoding.UTF8.GetBytes(script);
        entries["manifest.json"] = Encoding.UTF8.GetBytes(manifest);
        var package = new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.Build(entries)).Package!;
        return new PluginRunInput(
            package,
            new Dictionary<string, string> { ["server"] = "social.example", ["user"] = "owner" },
            new PluginSecretValues(new Dictionary<string, string> { ["token"] = Secret }),
            new PluginAccountIdentity("u1", "Owner"));
    }

    internal static string Module(string check, string read = "return { messages: [] };", string readOne = "return null;") =>
        "export function check(ctx) { " + check + " }\n"
        + "export function read(ctx) { " + read + " }\n"
        + "export function readOne(ctx, id, conversation) { " + readOne + " }\n";

    private sealed class FixedTimeProvider(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(now);
    }
}
