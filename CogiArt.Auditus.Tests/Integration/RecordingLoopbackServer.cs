// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A server on a real loopback port (chosen by the system, bound to 127.0.0.1 only) that keeps every request it received as sent over
/// the wire (method, path, query, all headers, body) and answers with what the test's function writes. It stands in for a speech
/// service, a cloud provider or a cleanup service, so the application's own HTTP clients and handlers run unchanged.
/// </summary>
/// <param name="app">The running web application</param>
/// <param name="received">The requests received so far</param>
/// <param name="port">The port the system chose</param>
/// <param name="answer">Holds the function that writes the answer of one request</param>
internal sealed class RecordingLoopbackServer(
    WebApplication app, ConcurrentQueue<RecordedHttpRequest> received, int port, StrongBox<Func<RecordedHttpRequest, HttpResponse, Task>> answer)
    : IAsyncDisposable
{
    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";

    internal int Port => port;

    /// <summary>The address by its IP literal, with a trailing slash.</summary>
    internal string Address => $"http://127.0.0.1:{port}/";

    internal IReadOnlyList<RecordedHttpRequest> Received => [.. received];

    /// <summary>The function that writes the answer of every following request.</summary>
    internal Func<RecordedHttpRequest, HttpResponse, Task> Answer
    {
        set => answer.Value = value;
    }

    internal void Clear() => received.Clear();

    /// <param name="respond">Writes the answer of one request until <see cref="Answer"/> replaces it</param>
    internal static async Task<RecordingLoopbackServer> StartAsync(Func<RecordedHttpRequest, HttpResponse, Task> respond)
    {
        var builder = WebApplication.CreateSlimBuilder();
        var app = builder.Build();
        app.Urls.Add(LoopbackAnyPortUrl);
        var received = new ConcurrentQueue<RecordedHttpRequest>();
        var answer = new StrongBox<Func<RecordedHttpRequest, HttpResponse, Task>>(respond);
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var body = await reader.ReadToEndAsync();
            var request = new RecordedHttpRequest(
                context.Request.Method,
                context.Request.Path + context.Request.QueryString,
                [.. context.Request.Headers.Select(header => new KeyValuePair<string, string>(header.Key, header.Value.ToString()))],
                body);
            received.Enqueue(request);
            await answer.Value!(request, context.Response);
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new RecordingLoopbackServer(app, received, new Uri(address).Port, answer);
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
