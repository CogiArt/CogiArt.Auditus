// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The names of the two HTTP clients the speech area of the CogiArt.Common library registers (the library's constants are internal; the
/// test <c>CogiArtCommonAdoptionTests</c> fails when the library registers another name). The library itself creates their handlers
/// without a cookie jar; <c>OutboundHttpClientCookieGuardTests</c> checks it.
/// </summary>
public static class CommonSpeechHttpClients
{
    public const string LocalStt = "local-stt";
    public const string LocalCleanup = "local-cleanup";
}
