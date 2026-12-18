// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// The two named HTTP clients the speech area of the Klacks.Common library registers (the library's constants are internal; the test
/// <c>KlacksCommonAdoptionTests</c> fails when the library registers another name). Their primary handler keeps the library's settings
/// (no redirect, no proxy) and loses its cookie jar: a cookie set by an answer of the speech or cleanup service is never sent back on a
/// later request. Registered after the library, so the change applies to the handler the library creates.
/// </summary>
public static class CommonSpeechHttpClients
{
    public const string LocalStt = "local-stt";
    public const string LocalCleanup = "local-cleanup";

    private static readonly string[] Names = [LocalStt, LocalCleanup];

    /// <param name="services">The application's services, after <c>AddKlacksCommon</c></param>
    public static IServiceCollection DisableCommonSpeechClientCookies(this IServiceCollection services)
    {
        foreach (var name in Names)
        {
            services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler((handler, _) => DisableCookies(handler));
        }

        return services;
    }

    private static void DisableCookies(HttpMessageHandler handler)
    {
        switch (handler)
        {
            case SocketsHttpHandler sockets:
                sockets.UseCookies = false;
                break;
            case HttpClientHandler client:
                client.UseCookies = false;
                break;
        }
    }
}
