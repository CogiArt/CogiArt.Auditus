// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;

namespace CogiArt.Auditus.Api.Infrastructure.Network;

/// <summary>
/// The second layer of the read-only rule, on the named HTTP client itself: every request that leaves through the client is checked
/// here, whoever built it. The address must be absolute and HTTPS on the default port, without user info, the request must not set its
/// own <c>Host</c> header, the address host must pass the allow-list's host predicate
/// (<see cref="ReadOnlyHttpAllowList.IsAllowedHost"/>), the method and the path of the request that is actually sent must pass the
/// allow-list, and the query and the body must pass the matched route; anything else throws <see cref="ReadOnlyRequestRefusedException"/>
/// before a connection is opened. A GET route never takes a body; when it carries its own <see cref="QueryRule"/>, that rule replaces
/// the client-wide key list: every key needs a value that passes the key's predicate after unescaping, no key may repeat, and every
/// required key must be present. A POST route never takes a query; with <see cref="RequestBodyRule.Empty"/> it takes no content at all,
/// otherwise the content must be a <see cref="ByteArrayContent"/> of type <c>application/json</c> (charset absent or UTF-8, no other
/// parameter), without content encoding or chunked transfer, with a declared length from 2 bytes to the list's
/// <see cref="ReadOnlyHttpAllowList.MaxBodyBytes"/> that equals the bytes, and the bytes must pass <see cref="RequestBodyCheck"/>. The
/// checked bytes are what is sent: the content is replaced by a new one holding exactly those bytes. Synchronous sending is refused
/// (it would skip this check). Nothing here logs; a refusal names neither the path nor the body. A handler made by
/// <see cref="PerRequest"/> (the one shared client of the channel plugins) has no list of its own: it takes the list bound to each
/// request under <see cref="AllowListOption"/>, with no client-wide query keys, and refuses a request without one. A handler with
/// its own list ignores a bound list, so a request can never widen a fixed client.
/// </summary>
public sealed class ReadOnlyRequestGuardHandler : DelegatingHandler
{
    /// <summary>
    /// The request option that carries the allow-list of one request through a <see cref="PerRequest"/> handler.
    /// </summary>
    public static readonly HttpRequestOptionsKey<ReadOnlyHttpAllowList> AllowListOption = new("CogiArt.Auditus.ReadOnlyAllowList");

    private static readonly IReadOnlySet<string> NoQueryKeys = new HashSet<string>(StringComparer.Ordinal);

    private readonly ReadOnlyHttpAllowList? _allowList;
    private readonly IReadOnlySet<string> _allowedQueryKeys;

    /// <param name="allowList">The allowed method and paths</param>
    /// <param name="allowedQueryKeys">The query keys a request may carry on a GET route without its own query rule</param>
    public ReadOnlyRequestGuardHandler(ReadOnlyHttpAllowList allowList, IReadOnlySet<string> allowedQueryKeys)
    {
        _allowList = allowList;
        _allowedQueryKeys = allowedQueryKeys;
    }

    private ReadOnlyRequestGuardHandler()
    {
        _allowedQueryKeys = NoQueryKeys;
    }

    /// <summary>
    /// A handler that checks every request against the allow-list bound to it under <see cref="AllowListOption"/>.
    /// </summary>
    public static ReadOnlyRequestGuardHandler PerRequest() => new();

    private const int QueryMarkLength = 1;
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';
    private const int KeyAndValue = 2;
    private const int MinBodyBytes = 2;
    private const string CharSetParameter = "charset";

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new ReadOnlyRequestRefusedException();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var allowList = _allowList ?? (request.Options.TryGetValue(AllowListOption, out var bound) ? bound : null);
        if (allowList is null
            || request.RequestUri is not { IsAbsoluteUri: true } uri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || request.Headers.Host is not null
            || !allowList.IsAllowedHost(uri.IdnHost)
            || allowList.RouteOf(request.Method, uri.AbsolutePath) is not { } route
            || !QueryPasses(uri.Query, route)
            || !await BodyPassesAsync(request, route, allowList.MaxBodyBytes, cancellationToken))
        {
            throw new ReadOnlyRequestRefusedException();
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static bool IsJsonUtf8(MediaTypeHeaderValue? contentType) =>
        contentType is not null
        && string.Equals(contentType.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase)
        && contentType.Parameters.All(parameter => string.Equals(parameter.Name, CharSetParameter, StringComparison.OrdinalIgnoreCase))
        && contentType.Parameters.Count <= 1
        && (contentType.CharSet is null
            || string.Equals(contentType.CharSet, Encoding.UTF8.WebName, StringComparison.OrdinalIgnoreCase));

    private static bool QueryMatches(string query, QueryRule rule)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (query.Length > 0)
        {
            foreach (var part in PartsOf(query))
            {
                var pair = part.Split(QueryAssign, KeyAndValue);
                if (pair.Length != KeyAndValue)
                {
                    return false;
                }

                var key = Uri.UnescapeDataString(pair[0]);
                if (!rule.Values.TryGetValue(key, out var isValue)
                    || !seen.Add(key)
                    || !isValue(Uri.UnescapeDataString(pair[1])))
                {
                    return false;
                }
            }
        }

        return rule.Required.IsSubsetOf(seen);
    }

    private static string[] PartsOf(string query) => query[QueryMarkLength..].Split(QueryJoin);

    private bool QueryPasses(string query, AllowedRoute route)
    {
        if (route.Method == HttpMethod.Post)
        {
            return query.Length == 0;
        }

        return route.Query is { } rule ? QueryMatches(query, rule) : QueryIsAllowed(query);
    }

    private static async Task<bool> BodyPassesAsync(
        HttpRequestMessage request, AllowedRoute route, int maxBodyBytes, CancellationToken cancellationToken)
    {
        if (route.Body is not { } rule || rule.IsEmpty)
        {
            return request.Content is null;
        }

        if (request.Content is not ByteArrayContent content
            || request.Headers.TransferEncodingChunked == true
            || request.Headers.TransferEncoding.Count > 0
            || !IsJsonUtf8(content.Headers.ContentType)
            || content.Headers.ContentEncoding.Count > 0
            || content.Headers.ContentLength is not { } length || length < MinBodyBytes || length > maxBodyBytes)
        {
            return false;
        }

        var bytes = await content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length != length || !RequestBodyCheck.Passes(bytes, rule))
        {
            return false;
        }

        var checkedContent = new ByteArrayContent(bytes);
        checkedContent.Headers.ContentType = content.Headers.ContentType;
        request.Content = checkedContent;
        content.Dispose();
        return true;
    }

    private bool QueryIsAllowed(string query)
    {
        if (query.Length == 0)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in PartsOf(query))
        {
            var key = Uri.UnescapeDataString(part.Split(QueryAssign)[0]);
            if (!_allowedQueryKeys.Contains(key) || !seen.Add(key))
            {
                return false;
            }
        }

        return true;
    }
}
