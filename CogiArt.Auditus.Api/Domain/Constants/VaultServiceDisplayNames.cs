// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The shown name of a vault service key, never translated (brand names): the display name of a service of
/// <see cref="KnownServices.All"/>, the product name of a chat kind with a web password login, and the key itself for anything else.
/// </summary>
public static class VaultServiceDisplayNames
{
    private static readonly IReadOnlyDictionary<string, string> ChatKindNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [VaultServiceKeys.KeyOf(SourceKind.Slack)] = "Slack",
        [VaultServiceKeys.KeyOf(SourceKind.Mastodon)] = "Mastodon",
        [VaultServiceKeys.KeyOf(SourceKind.Misskey)] = "Misskey",
        [VaultServiceKeys.KeyOf(SourceKind.HackerNews)] = "Hacker News",
        [VaultServiceKeys.KeyOf(SourceKind.Discourse)] = "Discourse",
    };

    /// <param name="serviceKey">A stored service key</param>
    public static string Of(string serviceKey) =>
        KnownServices.All.FirstOrDefault(service => service.Key == serviceKey)?.DisplayName
        ?? (ChatKindNames.TryGetValue(serviceKey, out var name) ? name : serviceKey);
}
