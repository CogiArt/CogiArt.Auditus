// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Gives every request of the in-memory test server the same direct caller address before the application's pipeline runs, so a test
/// can play a reverse proxy (an address inside the trusted proxy network) or a plain client; the forwarded headers middleware of the
/// application then decides as it would behind a real proxy. It has to run before the library's server mode, so register it with
/// <see cref="AddFirst"/>.
/// </summary>
/// <param name="peer">The address of the direct caller</param>
internal sealed class PeerAddressStartupFilter(IPAddress peer) : IStartupFilter
{
    /// <summary>Registers the filter in front of every other startup filter.</summary>
    /// <param name="services">The services of the test host</param>
    /// <param name="peer">The address of the direct caller</param>
    internal static void AddFirst(IServiceCollection services, IPAddress peer) =>
        services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(new PeerAddressStartupFilter(peer)));

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            context.Connection.RemoteIpAddress = peer;
            return following(context);
        });
        next(app);
    };
}
