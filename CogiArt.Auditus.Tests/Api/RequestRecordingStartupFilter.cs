// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Records what the application's pipeline sees of every request after the startup filters registered before it (the library's server
/// mode, which applies the forwarded headers): the client address and the scheme. Register it with <c>AddSingleton</c> so it runs after
/// the library's filter.
/// </summary>
internal sealed class RequestRecordingStartupFilter : IStartupFilter
{
    private readonly ConcurrentQueue<(IPAddress? Client, string Scheme)> _seen = new();

    internal IReadOnlyList<(IPAddress? Client, string Scheme)> Seen => [.. _seen];

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            _seen.Enqueue((context.Connection.RemoteIpAddress, context.Request.Scheme));
            return following(context);
        });
        next(app);
    };
}
