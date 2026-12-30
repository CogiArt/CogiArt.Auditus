// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Api;

/// <summary>Passes a request on while the other side counts as reachable.</summary>
internal sealed class SwitchableHandler(Func<bool> reachable, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        reachable() ? base.SendAsync(request, cancellationToken) : throw new HttpRequestException("unreachable");
}
