// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Network;
using CogiArt.Auditus.Api.Infrastructure.Security;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The plugin client without the web host (the command-line kit, tests): every client it makes sends through a per-request
/// <see cref="ReadOnlyRequestGuardHandler"/> in front of the given transport, with the defaults of the named client. Without a
/// transport it uses the hardened network handler of every web-source client (no redirect, no cookies, no proxy, private addresses
/// refused at connect time). The transport is shared and not disposed by the clients.
/// </summary>
public sealed class StandalonePluginHttpClientFactory : IHttpClientFactory, IDisposable
{
    private readonly HttpMessageHandler _pipeline;

    /// <param name="transport">The handler that really sends (a replay handler), or null for the hardened network handler</param>
    public StandalonePluginHttpClientFactory(HttpMessageHandler? transport = null)
    {
        var guard = ReadOnlyRequestGuardHandler.PerRequest();
        guard.InnerHandler = transport ?? NetworkHttpClientSetup.CreatePrimaryHandler(new DnsHostAddressResolver());
        _pipeline = guard;
    }

    public HttpClient CreateClient(string name)
    {
        var client = new HttpClient(_pipeline, disposeHandler: false)
        {
            Timeout = TimeSpan.FromSeconds(ChannelPluginHttpConstants.ClientOptions.TimeoutSeconds),
            MaxResponseContentBufferSize = ChannelPluginHttpConstants.ClientOptions.MaxResponseBytes,
        };
        NetworkHttpClientSetup.ApplyDefaultHeaders(client, ChannelPluginHttpConstants.ClientOptions);
        return client;
    }

    public void Dispose() => _pipeline.Dispose();
}
