// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Graph;

/// <summary>
/// Registers the named HTTP client for Microsoft Graph. Redirects are never followed (a redirect could carry the access token to
/// another host), no cookie jar is kept (a cookie set by an answer is never sent back), a request gives up after 30 seconds, an answer
/// larger than 64 KB is refused, and the client's own log lines are removed, because the request address carries the Message-ID in its
/// query (.NET also redacts queries in these logs by default).
/// </summary>
public static class GraphHttpClientSetup
{
    public static IServiceCollection AddMicrosoftGraphHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(
                GraphApiConstants.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(GraphApiConstants.HttpTimeoutSeconds);
                    client.MaxResponseContentBufferSize = GraphApiConstants.MaxResponseBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        return services;
    }
}
