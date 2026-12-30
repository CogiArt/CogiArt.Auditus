// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Takes the exchange request of a pairing to the library's source side and notes whether it accepts it. The caller gets no answer it
/// could use, so nothing is linked.
/// </summary>
internal sealed class ExchangeAtHouseHandler : HttpMessageHandler
{
    public IServiceProvider Services { get; set; } = null!;

    /// <summary>Hands the grant of an accepted exchange back, so the pairing is completed.</summary>
    public bool AnswersWithGrant { get; init; }

    /// <summary>Null while no request came.</summary>
    public bool? Accepted { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var exchange = await request.Content!.ReadFromJsonAsync<AppLinkExchangeRequest>(cancellationToken);
        await using var scope = Services.CreateAsyncScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .ExchangeAsync(exchange!, fromThisServer: true, cancellationToken);
        Accepted = outcome?.Response is not null;
        return AnswersWithGrant && outcome?.Response is { } grant
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(grant) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
