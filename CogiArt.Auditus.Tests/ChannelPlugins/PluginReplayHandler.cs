// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// A replay transport for plugin tests: answers each request with the function's answer and records method, address, headers and
/// body at send time.
/// </summary>
/// <param name="respond">Builds the answer of one request</param>
internal sealed class PluginReplayHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    internal List<(HttpMethod Method, Uri Uri, string Headers, string? Body)> Requests { get; } = [];

    internal TimeSpan Delay { get; set; } = TimeSpan.Zero;

    internal static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Requests)
        {
            Requests.Add((request.Method, request.RequestUri!, request.Headers.ToString(), body));
        }

        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        return respond(request);
    }
}
