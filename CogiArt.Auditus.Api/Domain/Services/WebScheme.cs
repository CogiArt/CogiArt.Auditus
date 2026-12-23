// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Whether an absolute address is a web address. <c>Uri.TryCreate</c> alone accepts more: <c>//host/path</c> (and on Linux
/// <c>/path</c>) become a <c>file</c> address.
/// </summary>
public static class WebScheme
{
    /// <param name="uri">An absolute address</param>
    public static bool IsHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
}
