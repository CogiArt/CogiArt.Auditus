// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A request as a <see cref="RecordingLoopbackServer"/> received it over the wire.
/// </summary>
/// <param name="Method">The HTTP method</param>
/// <param name="PathAndQuery">The path and the query string</param>
/// <param name="Headers">Every header sent, as name and value</param>
/// <param name="Body">The body as text</param>
internal sealed record RecordedHttpRequest(string Method, string PathAndQuery, IReadOnlyList<KeyValuePair<string, string>> Headers, string Body)
{
    internal const string AuthorizationHeader = "Authorization";

    /// <summary>The value of the authorization header; empty when none was sent.</summary>
    internal string Authorization =>
        Headers.Where(header => string.Equals(header.Key, AuthorizationHeader, StringComparison.OrdinalIgnoreCase))
            .Select(header => header.Value)
            .FirstOrDefault() ?? string.Empty;

    /// <summary>Everything the request carried as one text: method, path, query, every header name and value, and the body.</summary>
    internal string Everything =>
        string.Join('\n', [Method, PathAndQuery, .. Headers.Select(header => $"{header.Key}: {header.Value}"), Body]);
}
